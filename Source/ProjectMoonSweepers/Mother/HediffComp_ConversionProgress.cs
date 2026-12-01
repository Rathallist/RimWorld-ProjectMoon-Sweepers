using Verse;

namespace ProjectMoonSweepers
{
    public class HediffCompProperties_ConversionProgress : HediffCompProperties
    {
        // Vitesse de progression passive HORS Capsule, en sévérité par
        // jour — nettement plus lente que dans la Capsule (qui va de 0 à 1
        // en un jour ou deux via le carburant). Ici, ~50 jours pour finir
        // seul, sans Capsule.
        public float passiveSeverityPerDay = 0.02f;

        public HediffCompProperties_ConversionProgress()
        {
            this.compClass = typeof(HediffComp_ConversionProgress);
        }
    }

    /// <summary>
    /// Fait progresser la conversion passivement quand le pawn n'est PAS
    /// dans une Capsule (ex. éjecté avant la fin) — beaucoup plus lentement
    /// que le rythme piloté par le carburant dans CompConversionPod, qui
    /// continue de piloter directement la sévérité tant que le pawn y est
    /// contenu (ce comp ne fait rien dans ce cas, pour ne pas interférer).
    /// La complétion effective (à sévérité 1) est détectée et traitée par
    /// GameComponent_SweeperBonds (vérification périodique), pas ici — pour
    /// éviter de modifier la liste des hediffs du pawn pendant qu'elle est
    /// en cours de traitement par son propre tick.
    /// </summary>
    public class HediffComp_ConversionProgress : HediffComp
    {
        public HediffCompProperties_ConversionProgress Props => (HediffCompProperties_ConversionProgress)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);

            if (parent?.pawn == null) return;
            if (parent.pawn.ParentHolder is Building_ConversionPod) return; // la Capsule pilote directement

            severityAdjustment += Props.passiveSeverityPerDay / 60000f;
        }
    }
}
