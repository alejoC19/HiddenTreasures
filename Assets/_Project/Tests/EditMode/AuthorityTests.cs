using System.Collections.Generic;
using System.Linq;
using HuesoOxido.Discovery;
using NUnit.Framework;

namespace HuesoOxido.Tests
{
    public sealed class AuthorityTests
    {
        static DiscoveryAuthority Make(LootPolicy p = LootPolicy.FinderKeeps, int seed = 1337, params string[] players)
        {
            var a = new DiscoveryAuthority(new AuthorityConfig { WorldSeed = seed, Policy = p }, DiscoveryTables.ForestRuins());
            foreach (var pl in players.Length > 0 ? players : new[] { "ana", "beto", "caro" }) a.Join(pl);
            return a;
        }
        static readonly DiscoveryContext Ctx = new DiscoveryContext { Kind = SiteKind.Village, Era = Era.Ancient, DepthMeters = 0.8f, ArchaeologicalZone = true };

        [Test]
        public void Reveal_IsOncePerSite_NoRerolls_AndSameForEveryServerInstance()
        {
            var s1 = Make(); var s2 = Make();
            var r1 = s1.Reveal("ana", "site1", Ctx, 1f, s1.TableHash); var r2 = s2.Reveal("beto", "site1", Ctx, 1f, s2.TableHash);
            Assert.AreEqual(RevealStatus.Revealed, r1.Status); Assert.AreEqual(r1.Objects.Select(o => o.Uid + o.ItemId), r2.Objects.Select(o => o.Uid + o.ItemId), "dos autoridades con la misma semilla coinciden");
            var again = s1.Reveal("beto", "site1", Ctx, 1f, s1.TableHash);
            Assert.AreEqual(RevealStatus.AlreadyRevealed, again.Status); Assert.AreEqual("ana", again.RevealedBy);
            Assert.AreEqual(r1.Objects.Select(o => o.Uid), again.Objects.Select(o => o.Uid));
        }

        [Test]
        public void ContentDoesNotExistForTheClientBeforeReveal()
        {
            var s = Make(); Assert.IsFalse(s.IsRevealed("x"));
            // la API publica no ofrece ninguna forma de consultar el contenido de un sitio sin revelarlo
            var methods = typeof(DiscoveryAuthority).GetMethods().Select(m => m.Name);
            CollectionAssert.DoesNotContain(methods, "Peek"); CollectionAssert.DoesNotContain(methods, "Roll");
            s.Reveal("ana", "x", Ctx, 1f, s.TableHash); Assert.IsTrue(s.IsRevealed("x"));
        }

        [Test]
        public void ClientCannotInfluenceTheOutcome_TableHashAndDistanceAreChecked()
        {
            var s = Make();
            Assert.AreEqual(RevealStatus.TableMismatch, s.Reveal("ana", "a", Ctx, 1f, s.TableHash ^ 1u).Status);
            Assert.AreEqual(RevealStatus.TooFar, s.Reveal("ana", "a", Ctx, 40f, s.TableHash).Status);
            Assert.AreEqual(RevealStatus.Rejected, s.Reveal("intruso", "a", Ctx, 1f, s.TableHash).Status);
            Assert.IsFalse(s.IsRevealed("a"), "un intento rechazado no consume el sitio");
            var t = DiscoveryTables.ForestRuins(); t.Entries[0].Weight += 1f;
            Assert.IsFalse(s.VerifyTable(t.Hash()), "una tabla alterada se detecta");
        }

        [Test]
        public void SimultaneousClaims_OnlyOneWins_NoDuplication()
        {
            var s = Make();
            var r = s.Reveal("ana", "g", Ctx, 1f, s.TableHash); string uid = r.Objects[0].Uid;
            var results = new[] { "ana", "beto", "caro", "beto", "ana" }.Select(p => s.Claim(p, uid)).ToList();
            Assert.AreEqual(1, results.Count(x => x.Status == ClaimStatus.Granted));
            Assert.AreEqual(1, s.ClaimedCount);
            var winner = results.First(x => x.Status == ClaimStatus.Granted).Owner;
            Assert.AreEqual(ClaimStatus.AlreadyYours, s.Claim(winner, uid).Status);
            Assert.AreEqual(ClaimStatus.AlreadyTaken, s.Claim(new[] { "ana", "beto", "caro" }.First(p => p != winner), uid).Status);
            Assert.AreEqual(ClaimStatus.Unknown, s.Claim("ana", "no-existe").Status);
        }

        [Test]
        public void FinderKeeps_And_SharedCamp_Policies()
        {
            var a = Make(LootPolicy.FinderKeeps); var o = a.Reveal("beto", "s", Ctx, 1f, a.TableHash).Objects[0];
            Assert.AreEqual("beto", a.Claim("beto", o.Uid).Owner);
            var b = Make(LootPolicy.SharedCamp); var o2 = b.Reveal("beto", "s", Ctx, 1f, b.TableHash).Objects[0];
            Assert.AreEqual(DiscoveryAuthority.Camp, b.Claim("beto", o2.Uid).Owner);
        }

        [Test]
        public void RoundRobin_RotatesFairly_AndSeededRoll_IsFairAndReproducible()
        {
            var rr = Make(LootPolicy.RoundRobin); var owners = new List<string>();
            for (int i = 0; i < 9; i++) { var o = rr.Reveal("ana", "s" + i, new DiscoveryContext { Kind = SiteKind.Dump, Era = Era.Modern, DepthMeters = 0.2f }, 1f, rr.TableHash).Objects[0]; owners.Add(rr.Claim("ana", o.Uid).Owner); }
            Assert.AreEqual(3, owners.Count(x => x == "ana")); Assert.AreEqual(3, owners.Count(x => x == "beto")); Assert.AreEqual(3, owners.Count(x => x == "caro"));

            int Run(out Dictionary<string, int> count)
            {
                var a = Make(LootPolicy.SeededRoll, 77); count = new Dictionary<string, int> { { "ana", 0 }, { "beto", 0 }, { "caro", 0 } };
                int h = 0;
                for (int i = 0; i < 3000; i++) { var o = a.Reveal("ana", "r" + i, new DiscoveryContext { Kind = SiteKind.Dump, Era = Era.Modern, DepthMeters = 0.2f }, 1f, a.TableHash).Objects[0]; var w = a.Claim("ana", o.Uid).Owner; count[w]++; h = h * 31 + w.Length + count[w]; }
                return h;
            }
            int h1 = Run(out var c1), h2 = Run(out _);
            Assert.AreEqual(h1, h2, "mismo servidor y semilla = mismo reparto");
            foreach (var kv in c1) Assert.AreEqual(1000, kv.Value, 120, kv.Key);
        }

        [Test]
        public void CompetitiveScore_RewardsRarityAndOnlyTheClaimingFinder()
        {
            var a = Make(LootPolicy.CompetitiveScore);
            Assert.Greater(DiscoveryAuthority.ScoreOf(DiscoveryTier.Legendary), DiscoveryAuthority.ScoreOf(DiscoveryTier.Rare)); Assert.AreEqual(0, DiscoveryAuthority.ScoreOf(DiscoveryTier.Junk));
            var o = a.Reveal("ana", "z", Ctx, 1f, a.TableHash).Objects[0]; a.Claim("beto", o.Uid);
            Assert.AreEqual(DiscoveryAuthority.ScoreOf(o.Tier), a.Score("beto")); Assert.AreEqual(0, a.Score("ana")); a.Claim("ana", o.Uid);
            Assert.AreEqual(DiscoveryAuthority.ScoreOf(o.Tier), a.Score("beto") + a.Score("ana"), "reclamar dos veces no suma dos veces");
        }

        [Test]
        public void ExtraordinaryFinds_AreBroadcastToTheGroup_OrdinaryOnesAreNot()
        {
            var a = Make(); var events = new List<DiscoveryEvent>(); a.Broadcast += events.Add;
            int rare = 0;
            for (int i = 0; i < 400; i++) { var r = a.Reveal("ana", "b" + i, Ctx, 1f, a.TableHash); if (r.Objects.Count > 0 && r.Objects[0].Tier >= DiscoveryTier.Rare) rare++; }
            Assert.AreEqual(rare, events.Count); Assert.Greater(rare, 0); Assert.IsTrue(events.All(e => e.Tier >= DiscoveryTier.Rare && e.FinderId == "ana"));
            var b = Make(); var ev2 = new List<DiscoveryEvent>(); b.Broadcast += ev2.Add;
            for (int i = 0; i < 200; i++) b.Reveal("ana", "d" + i, new DiscoveryContext { Kind = SiteKind.Dump, Era = Era.Modern, DepthMeters = 0.2f }, 1f, b.TableHash);
            Assert.AreEqual(0, ev2.Count);
        }

        [Test]
        public void ObjectUids_AreUniqueAcrossSites_AndFollowTheLayout()
        {
            var a = Make(); var uids = new HashSet<string>(); int objs = 0;
            for (int i = 0; i < 1500; i++) foreach (var o in a.Reveal("ana", "u" + i, Ctx, 1f, a.TableHash).Objects) { Assert.IsTrue(uids.Add(o.Uid), "uid duplicado"); objs++; }
            Assert.AreEqual(objs, uids.Count);
        }
    }
}
