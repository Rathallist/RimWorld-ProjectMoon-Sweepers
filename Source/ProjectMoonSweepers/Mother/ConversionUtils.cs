using System.Linq;
using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Logique de finalisation d'une conversion (xénotype, idéologie,
    /// faction, guérison, retrait du hediff de suivi), partagée entre
    /// CompConversionPod (conversion terminée dans la Capsule) et
    /// HediffComp_ConversionProgress (conversion terminée passivement en
    /// dehors de la Capsule, après une éjection avant la fin).
    /// </summary>
    public static class ConversionUtils
    {
        public static void FinalizeConversion(Pawn convert)
        {
            if (convert == null || convert.Dead) return;

            XenotypeDef sweeperXeno = DefDatabase<XenotypeDef>.GetNamedSilentFail("PM_Sweeper");
            if (sweeperXeno != null && convert.genes != null)
            {
                convert.genes.SetXenotype(sweeperXeno);
            }

            if (ModsConfig.IdeologyActive && convert.ideo != null)
            {
                Ideo colonyIdeo = Faction.OfPlayer?.ideos?.PrimaryIdeo;
                if (colonyIdeo != null)
                    convert.ideo.SetIdeo(colonyIdeo);
            }

            try
            {
                if (convert.IsPrisonerOfColony && convert.guest != null)
                {
                    convert.guest.SetGuestStatus(null);
                }
                if (convert.Faction != Faction.OfPlayer)
                {
                    convert.SetFaction(Faction.OfPlayer);
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Transition de faction lors de la conversion échouée : " + e.Message);
            }

            HealAllInjuriesAndBadThoughts(convert);

            try
            {
                HediffDef hediffDef = DefDatabase<HediffDef>.GetNamedSilentFail("PM_ConversionProcess");
                Hediff h = hediffDef != null ? convert.health?.hediffSet?.GetFirstHediffOfDef(hediffDef) : null;
                if (h != null) convert.health.RemoveHediff(h);
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Retrait du hediff de conversion échoué : " + e.Message);
            }

            Messages.Message(
                "PM_ConversionPod_Complete".Translate(convert.LabelShort),
                convert, MessageTypeDefOf.PositiveEvent, historical: true);
        }

        private static void HealAllInjuriesAndBadThoughts(Pawn p)
        {
            try
            {
                var badHediffs = p.health.hediffSet.hediffs
                    .Where(h => h?.def != null && !h.def.defName.StartsWith("PM_")
                        && (h is Hediff_Injury || h.def.isBad))
                    .ToList();
                foreach (Hediff h in badHediffs)
                {
                    p.health.RemoveHediff(h);
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Guérison des blessures/maladies à la conversion échouée : " + e.Message);
            }

            try
            {
                if (p.needs?.AllNeeds != null)
                {
                    foreach (Need need in p.needs.AllNeeds)
                    {
                        if (need == null) continue;
                        need.CurLevel = need.MaxLevel;
                    }
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Restauration des besoins à la conversion échouée : " + e.Message);
            }

            try
            {
                var memories = p.needs?.mood?.thoughts?.memories?.Memories;
                if (memories != null)
                {
                    var bad = memories.Where(t => t.MoodOffset() < 0f).ToList();
                    foreach (Thought_Memory t in bad)
                    {
                        p.needs.mood.thoughts.memories.RemoveMemory(t);
                    }
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Nettoyage des pensées négatives à la conversion échoué : " + e.Message);
            }
        }
    }
}
