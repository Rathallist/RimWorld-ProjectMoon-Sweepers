using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Le Sweeper se rend jusqu'à la Mother ciblée (TargetA) et se sacrifie :
    /// il meurt et son Carburant Vital est directement injecté dans le
    /// réseau de la Mother.
    /// </summary>
    public class JobDriver_MotherSacrifice : JobDriver
    {
        private const TargetIndex MotherInd = TargetIndex.A;
        private Thing MotherThing => job.GetTarget(MotherInd).Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedNullOrForbidden(MotherInd);

            // Diagnostic : dit précisément POURQUOI/QUAND ce job se termine
            // (Succeeded, Incompletable, InterruptForced — c-à-d écrasé par
            // autre chose, Errored...). C'est l'info manquante pour savoir
            // si le job est écrasé ou s'il échoue silencieusement.
            AddFinishAction(cond =>
                Log.Message($"[ProjectMoon Sweepers] Sacrifice : job de {pawn.LabelShort} terminé — condition = {cond}, position finale = {pawn.Position}, cible = {MotherThing?.Position.ToString() ?? "NULL"}."));

            Toil logStart = new Toil();
            logStart.initAction = () =>
                Log.Message($"[ProjectMoon Sweepers] Sacrifice : {pawn.LabelShort} part vers {MotherThing?.LabelShort ?? "NULL"} en {MotherThing?.Position.ToString() ?? "?"} depuis {pawn.Position} (job actif : {pawn.CurJobDef?.defName ?? "NULL"}).");
            logStart.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return logStart;

            Toil goToMother = Toils_Goto.GotoThing(MotherInd, PathEndMode.Touch)
                .FailOnDespawnedNullOrForbidden(MotherInd);

            int lastLogTick = -9999;
            goToMother.tickAction = () =>
            {
                if (Find.TickManager.TicksGame - lastLogTick >= 120)
                {
                    lastLogTick = Find.TickManager.TicksGame;
                    Log.Message($"[ProjectMoon Sweepers] Sacrifice : {pawn.LabelShort} en route — position {pawn.Position}, moving={pawn.pather?.Moving}, destination={pawn.pather?.Destination}, job actif={pawn.CurJobDef?.defName ?? "NULL"}.");
                }
            };
            yield return goToMother;

            Toil sacrifice = new Toil();
            sacrifice.initAction = () =>
            {
                Log.Message($"[ProjectMoon Sweepers] Sacrifice : {pawn.LabelShort} est arrivé, déclenchement du sacrifice.");

                CompMotherCore core = (MotherThing as ThingWithComps)?.GetComp<CompMotherCore>();
                float gained = core?.EmergencyRefuel(MotherSacrificeUtils.SacrificeFuelAmount) ?? 0f;
                core?.NotifySacrificeMade();

                Messages.Message(
                    "PM_Mother_SacrificeMessage".Translate(pawn.LabelShort),
                    MotherThing, MessageTypeDefOf.NegativeEvent, historical: true);

                pawn.Kill(null, null);

                // Le corps est consommé par la Mother — pas de cadavre laissé sur place.
                pawn.Corpse?.Destroy(DestroyMode.Vanish);
            };
            sacrifice.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return sacrifice;
        }
    }
}
