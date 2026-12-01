using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Garde-fou actif sur Pawn_RelationsTracker.AddDirectRelation : dès
    /// qu'une relation touchant un Sweeper (dans un sens ou l'autre — le
    /// Sweeper OU l'autre pawn) est ajoutée, si ce n'est pas Voisin ou
    /// Famille choisie, on l'annule immédiatement.
    ///
    /// Remplace les correctifs précédents (au moment de la génération, de
    /// l'assignation du xénotype...) qui souffraient tous du même problème
    /// de timing : une relation Parent/Enfant peut être ajoutée APRÈS coup,
    /// quand l'ENFANT (pas encore Sweeper à ce moment, ou généré séparément)
    /// est lui-même généré et appelle AddDirectRelation en ciblant un
    /// Sweeper déjà entièrement configuré. Intercepter ici, au point de
    /// passage obligé final, ferme cet écart de timing pour de bon.
    /// </summary>
    public static class Patch_LogAddDirectRelation
    {
        private static readonly string[] AllowedRelationDefNames = { "PM_Voisin", "PM_ChosenFamily" };

        public static void Postfix(Pawn_RelationsTracker __instance, PawnRelationDef def, Pawn otherPawn)
        {
            if (def == null || otherPawn == null) return;

            Pawn owner = HarmonyLib.Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
            if (owner == null) return;

            bool ownerIsSweeper = SweeperUtils.IsSweeper(owner);
            bool otherIsSweeper = SweeperUtils.IsSweeper(otherPawn);
            if (!ownerIsSweeper && !otherIsSweeper) return;

            bool isAllowedDef = false;
            foreach (string allowed in AllowedRelationDefNames)
            {
                if (def.defName == allowed) { isAllowedDef = true; break; }
            }

            // Voisin/Famille choisie ne sont autorisées qu'ENTRE DEUX
            // Sweepers — jamais entre un Sweeper et un pawn ordinaire.
            if (isAllowedDef && ownerIsSweeper && otherIsSweeper) return;

            // Toute autre relation (parent/enfant/partenaire/etc.), ou
            // Voisin/Famille choisie touchant un non-Sweeper, est annulée
            // immédiatement.
            owner.relations.RemoveDirectRelation(def, otherPawn);
        }
    }
}

