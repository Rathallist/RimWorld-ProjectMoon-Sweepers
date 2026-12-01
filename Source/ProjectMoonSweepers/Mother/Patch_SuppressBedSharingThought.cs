using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Supprime les pensées liées au partage de lit (ex. "SharingBed") pour
    /// un Sweeper dont le lit assigné est une Fosse/un Nid Sweeper — ces
    /// bâtiments sont volontairement partagés à plusieurs, contrairement à
    /// un lit vanilla prévu pour un couple.
    ///
    /// Patché sur RimWorld.ThoughtWorker.CurrentState(Pawn) — le
    /// répartiteur COMMUN à toutes les sous-classes de ThoughtWorker
    /// (confirmé réel via une trace de pile observée plus tôt dans ce
    /// projet), plutôt que de deviner le nom exact de la sous-classe qui
    /// gère "SharingBed" spécifiquement.
    /// </summary>
    public static class Patch_SuppressBedSharingThought
    {
        private static readonly string[] BedSharingThoughtDefNames = { "SharingBed" };
        private static readonly System.Collections.Generic.HashSet<string> LoggedDefNames =
            new System.Collections.Generic.HashSet<string>();

        public static void Postfix(ThoughtWorker __instance, Pawn p, ref ThoughtState __result)
        {
            if (!__result.Active) return;
            if (__instance?.def == null || p == null) return;

            bool onSweeperPit = p.ownership?.OwnedBed is Building_SweeperPit;

            // DIAGNOSTIC : journalise (une seule fois par nom) toute pensée
            // active concernant un Sweeper assigné à une Fosse/un Nid, pour
            // identifier avec certitude celle qui applique le malus — "SharingBed"
            // est une supposition qui ne semble pas être la bonne.
            if (onSweeperPit && LoggedDefNames.Add(__instance.def.defName))
            {
                Log.Message($"[ProjectMoon Sweepers] DIAGNOSTIC pensée active sur Sweeper en Fosse/Nid : {__instance.def.defName}");
            }

            bool matches = false;
            foreach (string name in BedSharingThoughtDefNames)
            {
                if (__instance.def.defName == name) { matches = true; break; }
            }
            if (!matches) return;

            if (onSweeperPit)
            {
                __result = ThoughtState.Inactive;
            }
        }

        /// <summary>
        /// Variante sociale — certaines pensées liées au partage de lit sont
        /// susceptibles d'être dispatchées via CurrentSocialState(Pawn,Pawn)
        /// plutôt que CurrentState(Pawn), auquel cas le postfix ci-dessus ne
        /// les intercepterait jamais. Même logique, appliquée ici aussi.
        /// </summary>
        public static void PostfixSocial(ThoughtWorker __instance, Pawn p, Pawn otherPawn, ref ThoughtState __result)
        {
            if (!__result.Active) return;
            if (__instance?.def == null || p == null) return;

            bool onSweeperPit = p.ownership?.OwnedBed is Building_SweeperPit;

            if (onSweeperPit && LoggedDefNames.Add("SOCIAL:" + __instance.def.defName))
            {
                Log.Message($"[ProjectMoon Sweepers] DIAGNOSTIC pensée SOCIALE active sur Sweeper en Fosse/Nid : {__instance.def.defName}");
            }

            bool matches = false;
            foreach (string name in BedSharingThoughtDefNames)
            {
                if (__instance.def.defName == name) { matches = true; break; }
            }
            if (!matches) return;

            if (onSweeperPit)
            {
                __result = ThoughtState.Inactive;
            }
        }
    }
}
