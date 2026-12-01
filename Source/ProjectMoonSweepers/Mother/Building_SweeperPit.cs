using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// La Fosse Sweeper : hérite de Building_Bed pour profiter gratuitement
    /// de tout le mécanisme vanilla d'assignation par pawn, de partage
    /// multi-occupants (1 par case, comme un lit double), et de gain de
    /// confort/repos via le job "s'allonger" déjà géré nativement.
    ///
    /// N'importe quel colon PEUT y être assigné (pas de restriction dure) —
    /// mais seul un Sweeper y gagne le bonus de moral supplémentaire
    /// (obscurité, présence de Voisin/Famille choisie), géré par
    /// GameComponent_SweeperPitBonus plutôt qu'ici.
    /// </summary>
    public class Building_SweeperPit : Building_Bed
    {
        public override System.Collections.Generic.IEnumerable<Verse.Gizmo> GetGizmos()
        {
            foreach (Verse.Gizmo g in base.GetGizmos())
            {
                // Filtre le bascule "usage médical" — n'a pas de sens pour
                // une Fosse/un Nid Sweeper. Filtrage par texte plutôt que
                // par type exact (dont le nom n'est pas confirmé), pour
                // rester sûr même si l'identification n'est pas parfaite.
                string label = (g as Command)?.defaultLabel ?? "";
                if (label.IndexOf("medical", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || label.IndexOf("médical", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                yield return g;
            }
        }
    }
}
