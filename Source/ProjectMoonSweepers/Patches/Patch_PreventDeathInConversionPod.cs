using HarmonyLib;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Filet de sécurité : empêche purement et simplement la mort d'un pawn
    /// tant qu'il est contenu dans une Capsule de conversion, quelle que
    /// soit la cause (saignement, maladie, organe défaillant...). La
    /// Capsule soigne activement le saignement (voir CompConversionPod),
    /// mais ce patch garantit qu'aucune autre cause de mort ne peut
    /// s'appliquer pendant que le pawn est immergé.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), "Kill")]
    public static class Patch_PreventDeathInConversionPod
    {
        [HarmonyPrefix]
        public static bool Prefix(Pawn __instance)
        {
            if (__instance?.ParentHolder is Building_ConversionPod)
            {
                return false; // annule le Kill
            }
            return true;
        }
    }
}
