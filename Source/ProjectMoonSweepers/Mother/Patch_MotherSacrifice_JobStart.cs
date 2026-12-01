using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// La trace de jeu confirme que Verse.AI.MentalStateHandler.TryStartMentalState
    /// appelle pawn.jobs.StopAll() juste après avoir déclenché PostStart() sur
    /// le MentalState — annulant tout job démarré depuis PostStart lui-même.
    /// On patch donc TryStartMentalState en Postfix : à ce stade, tout le
    /// travail interne du handler (StopAll compris) est terminé, et démarrer
    /// le job ici tient.
    ///
    /// Signature réelle confirmée par diagnostic en jeu :
    /// TryStartMentalState(MentalStateDef stateDef, string reason, bool forced,
    ///   bool forceWake, bool causedByMood, Pawn otherPawn, bool transitionSilently,
    ///   bool causedByDamage, bool causedByPsycast)
    /// — "otherPawn" est un pawn tiers optionnel (souvent null), PAS le pawn
    /// en crise ! Le pawn concerné est le propriétaire du MentalStateHandler
    /// lui-même (__instance), récupéré via Traverse (nom exact de la
    /// propriété non confirmé, on tente Property puis Field).
    ///
    /// PAS de [HarmonyPatch] en attribut ici : appliqué manuellement depuis
    /// ModInit.TryPatchMotherSacrifice.
    /// </summary>
    public static class Patch_MotherSacrifice_JobStart
    {
        public static void Postfix(MentalStateHandler __instance, MentalStateDef stateDef)
        {
            if (stateDef == null || stateDef.defName != "PM_MotherSacrifice") return;

            Pawn pawn = GetHandlerPawn(__instance);
            Log.Message($"[ProjectMoon Sweepers] Sacrifice : Postfix TryStartMentalState appelé — stateDef={stateDef.defName}, pawn={pawn?.LabelShort ?? "NULL"}.");

            if (pawn == null)
            {
                Log.Warning("[ProjectMoon Sweepers] Sacrifice : impossible de récupérer le pawn depuis MentalStateHandler — abandon.");
                return;
            }

            // Vérifie que la crise est bien effectivement active sur ce pawn
            // (TryStartMentalState peut avoir échoué pour d'autres raisons).
            if (pawn.MentalState == null || pawn.MentalState.def != stateDef)
            {
                Log.Message($"[ProjectMoon Sweepers] Sacrifice : stateDef correspond mais MentalState actuel ne correspond pas (MentalState={pawn.MentalState?.def?.defName ?? "NULL"}) — abandon.");
                return;
            }

            CompMotherCore target = MotherSacrificeUtils.FindReachableMotherCore(pawn);
            if (target == null)
            {
                Log.Warning($"[ProjectMoon Sweepers] Sacrifice : aucune Mother atteignable pour {pawn.LabelShort}, annulation de la crise.");
                pawn.MentalState?.RecoverFromState();
                return;
            }

            try
            {
                Job job = JobMaker.MakeJob(
                    DefDatabase<JobDef>.GetNamed("PM_MotherSacrifice_Job"),
                    (Thing)target.parent);
                job.locomotionUrgency = LocomotionUrgency.Sprint;

                pawn.jobs.StartJob(job, JobCondition.InterruptForced);
                Log.Message($"[ProjectMoon Sweepers] Sacrifice : job démarré (post-StopAll) pour {pawn.LabelShort} vers {target.parent.LabelShort} (CurJobDef={pawn.CurJobDef?.defName ?? "NULL"}).");
            }
            catch (System.Exception e)
            {
                Log.Error($"[ProjectMoon Sweepers] Sacrifice : échec du démarrage du job pour {pawn.LabelShort} : {e}");
            }
        }

        private static Pawn GetHandlerPawn(MentalStateHandler handler)
        {
            if (handler == null) return null;

            Traverse prop = Traverse.Create(handler).Property("Pawn");
            if (prop.PropertyExists())
            {
                Pawn p = prop.GetValue<Pawn>();
                if (p != null) return p;
            }

            Traverse field = Traverse.Create(handler).Field("pawn");
            if (field.FieldExists())
            {
                return field.GetValue<Pawn>();
            }

            return null;
        }
    }
}
