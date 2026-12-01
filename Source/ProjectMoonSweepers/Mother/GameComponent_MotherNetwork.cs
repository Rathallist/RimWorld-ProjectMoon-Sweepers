using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Registre global (toutes cartes confondues) des Mothers actives.
    /// Sert à déterminer si AU MOINS UNE Mother de la colonie est à sec de
    /// Carburant Vital, pour :
    /// - appliquer le malus de moral "Mother affamée" à tous les Sweepers
    ///   (voir ThoughtWorker_MotherHungry), peu importe la carte ;
    /// - conditionner l'éligibilité de la crise de sacrifice (voir
    ///   MentalBreakWorker_MotherSacrifice), qui passe par le pool vanilla
    ///   de crises mentales ;
    /// - déclencher directement la crise pour tout Sweeper sous le seuil de
    ///   moral critique pendant que la Mother hurle, plutôt que de compter
    ///   uniquement sur le tirage aléatoire du pool vanilla (les Sweepers
    ///   sont résistants aux crises, donc le tirage seul ne suffit pas à
    ///   fiabiliser ce sacrifice "de dernier recours").
    /// </summary>
    public class GameComponent_MotherNetwork : GameComponent
    {
        private List<CompMotherCore> registered = new List<CompMotherCore>();

        // Sous ce seuil de moral, un Sweeper bascule automatiquement en
        // crise de sacrifice si la Mother hurle — indépendamment du tirage
        // aléatoire vanilla des crises mentales.
        private const float ForcedSacrificeMoodThreshold = 0.15f;
        private const int CheckIntervalTicks = 250;

        public GameComponent_MotherNetwork(Game game) { }

        public void Register(CompMotherCore core)
        {
            if (!registered.Contains(core)) registered.Add(core);
        }

        public void Deregister(CompMotherCore core)
        {
            registered.Remove(core);
        }

        public bool AnyMotherExists => registered.Count > 0;

        public bool AnyMotherStarving
        {
            get
            {
                for (int i = 0; i < registered.Count; i++)
                {
                    if (registered[i] != null && registered[i].IsStarving) return true;
                }
                return false;
            }
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            if (Find.TickManager.TicksGame % CheckIntervalTicks != 0) return;
            if (!AnyMotherStarving) return;

            MentalStateDef sacrificeDef = DefDatabase<MentalStateDef>.GetNamedSilentFail("PM_MotherSacrifice");
            if (sacrificeDef == null) return;

            foreach (Map map in Find.Maps)
            {
                IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < pawns.Count; i++)
                {
                    TryForceSacrificeIfCritical(pawns[i], sacrificeDef);
                }
            }
        }

        private void TryForceSacrificeIfCritical(Pawn p, MentalStateDef sacrificeDef)
        {
            if (p == null || p.Dead || p.Downed) return;
            if (!SweeperUtils.IsSweeper(p)) return;
            if (p.MentalState != null) return; // déjà en crise (peu importe laquelle)
            if (p.needs?.mood == null) return;
            if (p.needs.mood.CurLevel > ForcedSacrificeMoodThreshold) return;

            p.mindState?.mentalStateHandler?.TryStartMentalState(
                sacrificeDef, "PM_MotherSacrifice_ForcedReason".Translate(),
                forced: true, forceWake: false, causedByMood: true, otherPawn: null,
                transitionSilently: false, causedByDamage: false, causedByPsycast: false);
        }

        public static GameComponent_MotherNetwork Instance =>
            Current.Game?.GetComponent<GameComponent_MotherNetwork>();
    }
}
