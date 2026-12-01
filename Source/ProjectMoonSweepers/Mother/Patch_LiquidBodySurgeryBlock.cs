using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Postfix (dynamiquement enregistré, via ModInit.TryPatchLiquidBodySurgery)
    /// sur RecipeDef.AvailableOnNow — bloque, pour un pawn portant le gène
    /// PM_LiquidBody :
    /// - toute récolte d'organe (détectée par le nom de la recipe) ;
    /// - la pose d'implant sur un organe interne (cœur/estomac/cerveau) —
    ///   les membres externes (jambes/bras/yeux) restent autorisés.
    /// </summary>
    public static class Patch_LiquidBodySurgeryBlock
    {
        private static readonly string[] InternalOrganParts = { "Heart", "Stomach", "Brain" };

        public static void Postfix(RecipeDef __instance, Thing thing, BodyPartRecord part, ref bool __result)
        {
            if (!__result) return;

            Pawn pawn = thing as Pawn;
            if (pawn == null) return;

            GeneDef liquidBody = DefDatabase<GeneDef>.GetNamedSilentFail("PM_LiquidBody");
            if (liquidBody == null || pawn.genes == null || !pawn.genes.HasActiveGene(liquidBody)) return;

            // Récolte d'organe : détectée par le nom de la recipe OU de sa
            // workerClass — pas de champ dédié fiable trouvé, donc double
            // heuristique (le fichier vanilla s'appelle littéralement
            // Recipes_HarvestOrgans.xml, et la classe qui gère le retrait
            // d'une partie du corps s'appelle généralement Recipe_RemoveBodyPart).
            bool looksLikeHarvest =
                __instance.defName.IndexOf("Harvest", System.StringComparison.OrdinalIgnoreCase) >= 0
                || (__instance.workerClass != null
                    && __instance.workerClass.Name.IndexOf("RemoveBodyPart", System.StringComparison.OrdinalIgnoreCase) >= 0);

            if (looksLikeHarvest)
            {
                __result = false;
                return;
            }

            // Pose d'implant : bloquée uniquement sur un organe interne.
            if (__instance.addsHediff != null && part?.def != null)
            {
                foreach (string organDefName in InternalOrganParts)
                {
                    if (part.def.defName == organDefName)
                    {
                        __result = false;
                        return;
                    }
                }
            }
        }
    }
}
