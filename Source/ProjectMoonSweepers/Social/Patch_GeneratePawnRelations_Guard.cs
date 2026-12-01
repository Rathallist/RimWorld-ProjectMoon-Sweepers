using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Finalizer autour de Verse.PawnGenerator.GeneratePawnRelations, sur
    /// le même principe que Patch_PreApplyDamage_Guard (déjà éprouvé dans ce
    /// mod). Le Prefix/Postfix de Patch_StripSweeperGenRelations n'ont pas
    /// suffi à empêcher le plantage vanilla (NullReferenceException dans
    /// PawnRelationWorker_Parent.ResolveMyName / PawnRelationWorker_Sibling.CreateRelation
    /// en tentant de générer un enfant/frère-sœur pour un Sweeper) — le
    /// pawn/la requête ne portent pas encore de signal fiable indiquant
    /// "c'est un Sweeper" à ce stade précis de la génération. Plutôt que
    /// de continuer à deviner CE signal, on intercepte directement
    /// l'exception et on l'empêche de casser la génération du pawn.
    /// </summary>
    public static class Patch_GeneratePawnRelations_Guard
    {
        private static bool loggedOnce = false;

        public static System.Exception Finalizer(System.Exception __exception, Pawn __0)
        {
            if (__exception != null)
            {
                if (!loggedOnce)
                {
                    loggedOnce = true;
                    Log.Warning($"[ProjectMoon Sweepers] GeneratePawnRelations : exception interceptée pour {__0?.LabelShort ?? "?"} — génération poursuivie sans relations.\n{__exception}");
                }
                return null; // consomme l'exception, la génération continue
            }
            return null;
        }
    }
}
