using System;
using System.Collections.Generic;
using HuesoOxido.Core;

namespace HuesoOxido.Discovery
{
    public sealed class CleaningReport
    {
        public float CleanFraction, ConditionLost; public bool ReadyToIdentify; public List<Clue> Clues = new List<Clue>();
        public ResearchResult Cleaned;
    }

    public sealed class IdentifyReport
    {
        public bool Ok; public string Reason; public Appraisal Opinion; public string Inscription; public bool InscriptionNew;
    }

    /// <summary>
    /// Mesa de limpieza (logica pura): une la sesion de cepillado (CleaningSession), el estado de suciedad (FindWorkbook), el registro de
    /// investigacion (ResearchLog) y el codice. Cada paso es idempotente y nunca baja una etapa; cepillar de nuevo solo mejora la suciedad.
    /// </summary>
    public sealed class CleaningBench
    {
        public const float BrushQuality = 0.7f, HandQuality = 0.2f;
        readonly FindWorkbook _wb; readonly ResearchLog _research; readonly Codex _codex;

        public CleaningBench(FindWorkbook wb, ResearchLog research, Codex codex) { _wb = wb; _research = research; _codex = codex; }

        public static float ToolQuality(bool hasBrush) => hasBrush ? BrushQuality : HandQuality;

        /// <summary>Se puede limpiar lo que tiene perfil historico (no la chatarra) y todavia no esta identificado.</summary>
        public bool CanClean(ItemInstance item)
            => item != null && !item.DefinitionId.StartsWith("junk_", StringComparison.Ordinal) && _research.StageOf(item.Uid) < ResearchStage.Identified;

        public CleaningSession Begin(ItemInstance item, float toolQuality)
        {
            var st = _wb.State(item);
            return new CleaningSession(item, FindProfiles.Get(item.DefinitionId), st.Authentic, toolQuality);
        }

        public CleaningReport Finish(CleaningSession session, ItemInstance item)
        {
            var o = session.Finish();
            var st = _wb.State(item);
            float target = 1f - o.CleanFraction;                          // suciedad que dejo esta sesion
            if (target < st.Dirt) _wb.Clean(item, BrushQuality, (st.Dirt - target) / (0.5f + BrushQuality));   // calidad alta: no suma danio doble
            var res = _research.MarkCleaned(item, 1f - _wb.State(item).Dirt);
            if (_research.StageOf(item.Uid) >= ResearchStage.Cleaned) _codex.NoteStage(item.DefinitionId, ResearchStage.Cleaned);
            return new CleaningReport { CleanFraction = 1f - _wb.State(item).Dirt, ConditionLost = o.ConditionLost, Clues = o.Clues, Cleaned = res, ReadyToIdentify = CanIdentify(item) };
        }

        public bool CanIdentify(ItemInstance item)
            => item != null && _research.StageOf(item.Uid) >= ResearchStage.Cleaned && _research.StageOf(item.Uid) < ResearchStage.Identified && _wb.CanIdentify(item);

        /// <summary>Identifica la pieza y lee su inscripcion (si la tiene; eso puede desbloquear una pista). No revela la autenticidad: solo una opinion segun las pistas.</summary>
        public IdentifyReport Identify(ItemInstance item, IReadOnlyList<Clue> clues)
        {
            if (!CanIdentify(item)) return new IdentifyReport { Reason = "Primero hay que limpiarla mejor." };
            _wb.Identify(item);
            _research.MarkIdentified(item);
            _codex.NoteStage(item.DefinitionId, ResearchStage.Identified);
            var rep = new IdentifyReport { Ok = true };
            var read = _research.ReadInscription(item, out var text);
            if (read == ResearchResult.Done || read == ResearchResult.AlreadyDone) { rep.Inscription = text; rep.InscriptionNew = read == ResearchResult.Done; }
            rep.Opinion = Appraisal.From(clues ?? new List<Clue>(), ResearchLog.ReferenceBonus(_codex.DocumentedInSameSet(item.DefinitionId)));
            return rep;
        }
    }
}
