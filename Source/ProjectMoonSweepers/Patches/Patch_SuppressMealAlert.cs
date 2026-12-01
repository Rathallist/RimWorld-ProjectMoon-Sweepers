using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Postfix appliqué (dynamiquement, via ModInit.TryPatchMealAlert) sur
    /// la méthode GetReport() de toute classe Alert dont le nom contient
    /// "Meal" — supprime l'alerte "besoin d'une source de repas" quand tous
    /// les colons de la carte sont des Sweepers (qui ne mangent pas, juste
    /// du Carburant Vital).
    /// </summary>
    public static class Patch_SuppressMealAlert
    {
        public static void Postfix(ref AlertReport __result)
        {
            if (!__result.active) return;

            foreach (Map map in Find.Maps)
            {
                System.Collections.Generic.List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
                if (colonists.Count == 0) continue;

                bool allSweepers = true;
                for (int i = 0; i < colonists.Count; i++)
                {
                    if (!SweeperUtils.IsSweeper(colonists[i])) { allSweepers = false; break; }
                }

                if (allSweepers)
                {
                    __result = AlertReport.Inactive;
                    return;
                }
            }
        }
    }
}
