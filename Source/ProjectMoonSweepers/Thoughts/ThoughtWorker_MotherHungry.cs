using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Pensée situationnelle : s'applique à TOUS les Sweepers de la colonie,
    /// quelle que soit la carte où ils se trouvent, dès qu'AU MOINS UNE
    /// Mother de la colonie est à sec de Carburant Vital (consommation
    /// passive non satisfaite). Voir GameComponent_MotherNetwork.
    /// </summary>
    public class ThoughtWorker_MotherHungry : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p == null || !SweeperUtils.IsSweeper(p))
                return ThoughtState.Inactive;

            GameComponent_MotherNetwork net = GameComponent_MotherNetwork.Instance;
            if (net == null || !net.AnyMotherStarving)
                return ThoughtState.Inactive;

            return ThoughtState.ActiveAtStage(0);
        }
    }
}
