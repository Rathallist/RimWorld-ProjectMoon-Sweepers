using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Worker minimal pour la relation "Voisin" : ne doit JAMAIS être
    /// générée automatiquement à la création d'un pawn (arbre familial,
    /// backstory) — uniquement ajoutée explicitement par
    /// GameComponent_SweeperBonds via AddDirectRelation.
    /// </summary>
    public class PawnRelationWorker_Voisin : PawnRelationWorker
    {
        public override float GenerationChance(Pawn me, Pawn other, PawnGenerationRequest request)
        {
            return 0f;
        }
    }
}
