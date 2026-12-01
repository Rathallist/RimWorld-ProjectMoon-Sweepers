using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// La Mother : hub central de la structure. Ne produit plus rien
    /// elle-même (voir Building_CreationChamber pour la production, et
    /// Building_ConversionPod pour la conversion) — elle fournit le niveau,
    /// la capacité de structures liées, et l'entretien passif en Carburant
    /// Vital (voir CompMotherCore).
    ///
    /// Toute la logique de niveau/capacité/liaison vit dans CompMotherCore
    /// et CompMotherLink ; cette classe reste volontairement simple.
    /// </summary>
    public class Building_Mother : Building
    {
    }
}
