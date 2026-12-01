using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Empêche toute blessure/maladie de cibler un organe interne
    /// (cœur/estomac/cerveau) chez un pawn au corps liquide (PM_LiquidBody)
    /// — il n'a plus d'organe biologique à cet endroit. Les hediffs sans
    /// partie ciblée (part == null) sont laissés passer, ce qui couvre la
    /// plupart des états mentaux (pas de BodyPartRecord associé). Nos
    /// propres hediffs (PM_...) sont toujours autorisés.
    ///
    /// Enregistré dynamiquement (via ModInit.TryPatchLiquidBodyNoInternalHarm)
    /// sur Pawn_HealthTracker.AddHediff — potentiellement plusieurs
    /// surcharges (Hediff existant vs HediffDef à construire), chacune
    /// gérée séparément ci-dessous.
    /// </summary>
    public static class Patch_LiquidBodyNoInternalHarm
    {
        private static readonly string[] InternalOrganParts = { "Heart", "Stomach", "Brain" };

        public static bool PrefixHediffInstance(Pawn_HealthTracker __instance, Hediff hediff, BodyPartRecord part)
        {
            return Allow(__instance, hediff?.def, part ?? hediff?.Part);
        }

        public static bool PrefixHediffDef(Pawn_HealthTracker __instance, HediffDef def, BodyPartRecord part)
        {
            return Allow(__instance, def, part);
        }

        private static bool Allow(Pawn_HealthTracker tracker, HediffDef def, BodyPartRecord part)
        {
            if (def == null || tracker == null) return true;
            if (def.defName.StartsWith("PM_")) return true; // nos propres hediffs toujours autorisés
            if (part?.def == null) return true; // pas de partie ciblée (couvre l'essentiel du mental)

            bool isInternalOrgan = false;
            foreach (string organ in InternalOrganParts)
            {
                if (part.def.defName == organ) { isInternalOrgan = true; break; }
            }
            if (!isInternalOrgan) return true;

            Pawn pawn = HarmonyLib.Traverse.Create(tracker).Field("pawn").GetValue<Pawn>();
            if (pawn == null) return true;

            GeneDef liquidBody = DefDatabase<GeneDef>.GetNamedSilentFail("PM_LiquidBody");
            if (liquidBody == null || pawn.genes == null || !pawn.genes.HasActiveGene(liquidBody)) return true;

            return false; // bloque
        }
    }
}
