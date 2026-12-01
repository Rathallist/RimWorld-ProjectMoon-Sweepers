using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Pensée situationnelle : s'applique à tous les Sweepers de la colonie
    /// quand AUCUNE Mother n'existe nulle part (aucune carte). Distinct de
    /// ThoughtWorker_MotherHungry (qui suppose qu'une Mother existe mais
    /// manque de carburant) — les deux sont naturellement exclusifs, puisque
    /// GameComponent_MotherNetwork.AnyMotherStarving ne peut être vrai que
    /// s'il y a au moins une Mother enregistrée.
    /// </summary>
    public class ThoughtWorker_NoMother : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p)
        {
            if (p == null || !SweeperUtils.IsSweeper(p))
                return ThoughtState.Inactive;

            GameComponent_MotherNetwork net = GameComponent_MotherNetwork.Instance;
            if (net == null || net.AnyMotherExists)
                return ThoughtState.Inactive;

            return ThoughtState.ActiveAtStage(0);
        }
    }
}
