using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Postfix appliqué (dynamiquement, via ModInit.TryPatchSweeperGenRelations)
    /// sur PawnGenerator.GeneratePawn — attrape TOUT point de génération
    /// d'un Sweeper, y compris l'écran de personnalisation des colons de
    /// départ (avant même que la carte existe), là où un nettoyage
    /// après-coup dans un GameComponent arrive trop tard.
    /// </summary>
    public static class Patch_StripSweeperGenRelations
    {
        public static void Postfix(ref Pawn __result)
        {
            if (__result == null || !SweeperUtils.IsSweeper(__result)) return;
            GameComponent_SweeperBonds.StripAllRelations(__result);
            GameComponent_SweeperBonds.StripImplants(__result);
        }

        /// <summary>
        /// Prefix dédié pour Verse.PawnGenerator.GeneratePawnRelations —
        /// court-circuite ENTIÈREMENT la méthode pour un Sweeper plutôt que
        /// de nettoyer après coup. Nécessaire car vanilla plante lui-même
        /// (NullReferenceException dans PawnRelationWorker_Parent.ResolveMyName)
        /// en tentant de générer un enfant pour un Sweeper de départ — le
        /// Postfix ci-dessous arrive trop tard, le crash a déjà eu lieu
        /// avant que le nettoyage ne puisse s'exécuter.
        /// </summary>
        public static bool PrefixRelationsStep(Pawn __0, ref PawnGenerationRequest __1)
        {
            // Au moment où GeneratePawnRelations tourne, le pawn n'a pas
            // encore forcément son xénotype assigné (confirmé par crash en
            // jeu : SweeperUtils.IsSweeper(__0) renvoyait false ici). On
            // vérifie donc AUSSI la requête de génération elle-même — si
            // elle demande explicitement le xénotype Sweeper, on saute la
            // méthode même si le pawn ne le reflète pas encore.
            bool isSweeperAlready = __0 != null && SweeperUtils.IsSweeper(__0);
            bool isSweeperRequested = __1.ForcedXenotype != null && __1.ForcedXenotype.defName == "PM_Sweeper";
            if (isSweeperAlready || isSweeperRequested) return false; // saute la méthode entière
            return true;
        }

        /// <summary>
        /// Postfix dédié pour Verse.PawnGenerator.GeneratePawnRelations —
        /// une méthode SÉPARÉE de GeneratePawn, spécifiquement chargée de
        /// tisser les relations entre plusieurs colons de départ (confirmé
        /// via une trace de crash d'un autre mod : RimWorld.PawnRelationWorker_Lover.CreateRelation
        /// → Pawn_RelationsTracker.AddDirectRelation, appelée depuis
        /// GeneratePawnRelations). Injection positionnelle (__0) : le nom
        /// exact du paramètre n'est pas confirmé, seul son type (Pawn, en
        /// première position) l'est via la trace. Filet de sécurité
        /// résiduel au cas où le Prefix ci-dessus ne suffise pas (ex. si
        /// IsSweeper ne peut pas encore être déterminé à ce stade précis).
        /// </summary>
        public static void PostfixRelationsStep(Pawn __0)
        {
            if (__0 == null || !SweeperUtils.IsSweeper(__0)) return;
            GameComponent_SweeperBonds.StripAllRelations(__0);
            GameComponent_SweeperBonds.StripImplants(__0);
        }

        /// <summary>
        /// Postfix dédié pour Pawn_GeneTracker.SetXenotype — le moment
        /// exact où un pawn DEVIENT Sweeper, qui peut arriver APRÈS sa
        /// génération (ex. l'écran de personnalisation des colons de
        /// départ génère d'abord un pawn "brut", puis assigne le xénotype
        /// choisi séparément — nos patches sur GeneratePawn/
        /// GeneratePawnRelations s'exécutent donc trop tôt, avant que le
        /// pawn soit reconnu comme Sweeper). Récupère le pawn propriétaire
        /// via Traverse (nom de champ non confirmé), comme SetStoryField
        /// ailleurs dans ce mod.
        /// </summary>
        public static void PostfixSetXenotype(RimWorld.Pawn_GeneTracker __instance)
        {
            Pawn pawn = HarmonyLib.Traverse.Create(__instance).Field("pawn").GetValue<Pawn>();
            if (pawn == null || !SweeperUtils.IsSweeper(pawn)) return;
            GameComponent_SweeperBonds.StripAllRelations(pawn);
            GameComponent_SweeperBonds.StripImplants(pawn);
        }
    }
}
