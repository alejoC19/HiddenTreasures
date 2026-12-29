using System;
using System.Collections.Generic;

namespace HuesoOxido.Discovery
{
    /// <summary>
    /// Autoridad de descubrimientos. Logica pura SIN red: define lo que el servidor decide y el cliente solo pide.
    /// Offline, el mismo codigo corre localmente (host = autoridad). Principios: el cliente envia intenciones (sitio, operationId), nunca
    /// resultados ni probabilidades; el contenido de un sitio no existe para el cliente hasta que se revela; cada objeto tiene un uid emitido
    /// por la autoridad; todo reclamo es atomico e idempotente.
    /// </summary>
    public enum RevealStatus { Revealed, AlreadyRevealed, TooFar, Rejected, TableMismatch }

    public sealed class RevealedObject { public string Uid; public string ItemId; public DiscoveryTier Tier; public int FragmentIndex, FragmentCount; }

    public sealed class RevealResult
    {
        public RevealStatus Status;
        public string SiteId, RevealedBy;
        public readonly List<RevealedObject> Objects = new List<RevealedObject>();
    }

    public enum ClaimStatus { Granted, AlreadyYours, AlreadyTaken, Unknown }
    public sealed class ClaimResult { public ClaimStatus Status; public string Owner; }

    /// <summary>Politica de reparto configurable al crear la expedicion.</summary>
    public enum LootPolicy { FinderKeeps = 0, SharedCamp = 1, RoundRobin = 2, SeededRoll = 3, CompetitiveScore = 4 }

    public sealed class AuthorityConfig
    {
        public int WorldSeed;
        public float MaxReachMeters = 3.5f;       // distancia maxima plausible entre jugador y sitio al excavar
        public LootPolicy Policy = LootPolicy.FinderKeeps;
        public DiscoveryTier BroadcastFrom = DiscoveryTier.Rare;
    }

    public struct DiscoveryEvent { public string SiteId, FinderId, ItemId; public DiscoveryTier Tier; }

    /// <summary>Servidor de descubrimientos (o host offline). Un sitio se sortea UNA vez; repetir la peticion devuelve lo mismo.</summary>
    public sealed class DiscoveryAuthority
    {
        readonly AuthorityConfig _cfg; readonly DiscoveryTable _table;
        readonly Dictionary<string, RevealResult> _revealed = new Dictionary<string, RevealResult>();
        readonly Dictionary<string, string> _owner = new Dictionary<string, string>();       // uid -> propietario
        readonly Dictionary<string, RevealedObject> _byUid = new Dictionary<string, RevealedObject>();
        readonly Dictionary<string, int> _score = new Dictionary<string, int>();
        readonly List<string> _players = new List<string>();
        int _rr;
        public event Action<DiscoveryEvent> Broadcast;

        public DiscoveryAuthority(AuthorityConfig cfg, DiscoveryTable table) { _cfg = cfg; _table = table; }
        public uint TableHash => _table.Hash();
        public IReadOnlyList<string> Players => _players;

        public void Join(string playerId) { if (!string.IsNullOrEmpty(playerId) && !_players.Contains(playerId)) { _players.Add(playerId); _score[playerId] = 0; } }

        /// <summary>El cliente anuncia el hash de su tabla: si no coincide, no se juega (nadie cambio probabilidades).</summary>
        public bool VerifyTable(uint clientHash) => clientHash == TableHash;

        /// <summary>Uid emitido por la autoridad: estable y sin azar del cliente.</summary>
        public string UidFor(string siteId, int index) => DiscoveryGenerator.SeedFor(_cfg.WorldSeed, siteId + "#" + index).ToString("x8");

        /// <summary>El contenido NO existe para el cliente antes de revelar: no hay forma de consultarlo.</summary>
        public bool IsRevealed(string siteId) => _revealed.ContainsKey(siteId ?? "");

        public RevealResult Reveal(string playerId, string siteId, DiscoveryContext ctx, float playerDistance, uint clientTableHash)
        {
            if (!_players.Contains(playerId ?? "") || string.IsNullOrEmpty(siteId)) return new RevealResult { Status = RevealStatus.Rejected, SiteId = siteId };
            if (!VerifyTable(clientTableHash)) return new RevealResult { Status = RevealStatus.TableMismatch, SiteId = siteId };
            if (_revealed.TryGetValue(siteId, out var prev))
            {
                var again = new RevealResult { Status = RevealStatus.AlreadyRevealed, SiteId = siteId, RevealedBy = prev.RevealedBy };
                again.Objects.AddRange(prev.Objects); return again;      // nadie puede "volver a tirar" un sitio
            }
            if (playerDistance > _cfg.MaxReachMeters) return new RevealResult { Status = RevealStatus.TooFar, SiteId = siteId };

            var site = DiscoveryGenerator.Roll(ctx, _table, _cfg.WorldSeed, siteId);
            var res = new RevealResult { Status = RevealStatus.Revealed, SiteId = siteId, RevealedBy = playerId };
            if (site != null)
            {
                var layout = SiteLayout.Build(site, _cfg.WorldSeed, siteId, ctx.DepthMeters, false);
                for (int i = 0; i < layout.Count; i++)
                {
                    var o = new RevealedObject { Uid = UidFor(siteId, i), ItemId = site.Entry.ItemId, Tier = site.Entry.Tier, FragmentIndex = layout[i].FragmentIndex, FragmentCount = layout[i].FragmentCount };
                    res.Objects.Add(o); _byUid[o.Uid] = o;
                }
            }
            _revealed[siteId] = res;
            if (res.Objects.Count > 0 && res.Objects[0].Tier >= _cfg.BroadcastFrom)
                Broadcast?.Invoke(new DiscoveryEvent { SiteId = siteId, FinderId = playerId, ItemId = res.Objects[0].ItemId, Tier = res.Objects[0].Tier });
            return res;
        }

        /// <summary>Reclamo atomico: el primero valido gana; el resto recibe AlreadyTaken. Repetir el reclamo propio es seguro.</summary>
        public ClaimResult Claim(string playerId, string objectUid)
        {
            if (!_players.Contains(playerId ?? "") || !_byUid.TryGetValue(objectUid ?? "", out var obj)) return new ClaimResult { Status = ClaimStatus.Unknown };
            if (_owner.TryGetValue(objectUid, out var cur)) return new ClaimResult { Status = cur == playerId ? ClaimStatus.AlreadyYours : ClaimStatus.AlreadyTaken, Owner = cur };
            string owner = Assign(playerId, obj);
            _owner[objectUid] = owner;
            if (_score.ContainsKey(owner)) _score[owner] += ScoreOf(obj.Tier);
            return new ClaimResult { Status = ClaimStatus.Granted, Owner = owner };
        }

        public const string Camp = "camp";

        string Assign(string finder, RevealedObject obj)
        {
            switch (_cfg.Policy)
            {
                case LootPolicy.SharedCamp: return Camp;
                case LootPolicy.RoundRobin: { var p = _players[_rr % _players.Count]; _rr++; return p; }
                case LootPolicy.SeededRoll:
                    // sorteo con semilla del servidor: reproducible y verificable, imposible de empujar desde el cliente
                    return _players[(int)((uint)DiscoveryGenerator.SeedFor(_cfg.WorldSeed, "roll:" + obj.Uid) % (uint)_players.Count)];
                default: return finder;      // FinderKeeps y CompetitiveScore: se lo queda quien lo encuentra (el competitivo puntua)
            }
        }

        public static int ScoreOf(DiscoveryTier t) => t == DiscoveryTier.Junk ? 0 : (int)t * (int)t;      // 1,4,9,16,25,36
        public int Score(string playerId) => _score.TryGetValue(playerId ?? "", out var s) ? s : 0;
        public string OwnerOf(string uid) => _owner.TryGetValue(uid ?? "", out var o) ? o : null;
        public int ClaimedCount => _owner.Count;
    }
}
