using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Fait rester le pawn dans la Fosse/le Nid jusqu'à ce que son Confort
    /// atteigne le maximum, plutôt que de réutiliser JobDefOf.LayDown
    /// (vanilla), dont la condition de fin est liée au besoin de Sommeil —
    /// presque toujours déjà satisfait chez un Sweeper, d'où une sortie
    /// quasi instantanée du job vanilla.
    /// </summary>
    public class JobDriver_SweeperPitRelax : JobDriver
    {
        private static readonly StatDef ComfortStat = DefDatabase<StatDef>.GetNamedSilentFail("Comfort");

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            // Chaque pawn réserve sa PROPRE case dans l'emprise de la fosse
            // (choisie par GameComponent_SweeperPitBonus avant le
            // StartJob), pas le bâtiment entier — comme vanilla le fait
            // pour les lits à plusieurs places. maxPawns>1 sur un Thing
            // unique n'a pas d'effet utile (confirmé par un avertissement
            // du jeu lui-même) ; la case, elle, n'admet qu'un occupant.
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.B);

            yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);

            Toil relax = new Toil();
            relax.tickAction = () =>
            {
                Need comfort = pawn.needs?.comfort;
                if (comfort == null)
                {
                    ReadyForNextToil();
                    return;
                }

                // Applique directement le gain de confort plutôt que de
                // compter sur le recalcul passif de vanilla (qui ne se
                // déclenche que pour une posture assis/allongé — un pawn
                // simplement debout sur la fosse n'en bénéficie pas). Le
                // taux suit le stat Confort du bâtiment (TargetB) : quelques
                // heures pour remonter au maximum sur une fosse de bonne
                // qualité.
                float pitComfort = (ComfortStat != null ? job.targetB.Thing?.GetStatValue(ComfortStat) : null) ?? 0.3f;
                comfort.CurLevel = System.Math.Min(1f, comfort.CurLevel + (pitComfort * 0.0006f));

                if (comfort.CurLevel >= 0.999f)
                {
                    ReadyForNextToil();
                }
            };
            relax.defaultCompleteMode = ToilCompleteMode.Never;
            relax.socialMode = RandomSocialMode.SuperActive;
            yield return relax;
        }
    }
}
