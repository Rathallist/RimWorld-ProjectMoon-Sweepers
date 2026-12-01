using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Crise mentale spécifique aux Sweepers : quand la Mother de la colonie
    /// est à sec, un Sweeper au moral trop bas peut se rendre spontanément
    /// à la Mother la plus proche pour se sacrifier et la ravitailler.
    /// Intégrée au pool vanilla de crises mentales (MentalBreakDef) — voir
    /// MentalBreakWorker_MotherSacrifice pour la condition d'éligibilité.
    ///
    /// Le démarrage du job N'EST PAS fait ici (dans PostStart) : trace en
    /// jeu confirmée — MentalStateHandler.TryStartMentalState appelle
    /// pawn.jobs.StopAll() juste après le retour de PostStart(), ce qui
    /// annule instantanément tout job assigné à ce moment (condition
    /// InterruptForced, déclenché depuis StopAll lui-même). Le job est donc
    /// démarré depuis un Harmony postfix sur TryStartMentalState — voir
    /// Patch_MotherSacrifice_JobStart — qui s'exécute une fois tout le
    /// travail interne du handler (dont ce StopAll) terminé.
    /// Cette classe ne fait donc rien de plus que la classe MentalState de
    /// base ; elle existe pour rester adressable par nom depuis le XML et
    /// pour une éventuelle logique future (ex. effets visuels au démarrage).
    /// </summary>
    public class MentalState_MotherSacrifice : MentalState
    {
    }
}
