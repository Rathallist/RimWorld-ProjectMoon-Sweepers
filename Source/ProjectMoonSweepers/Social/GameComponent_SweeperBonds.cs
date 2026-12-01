using System.Collections.Generic;
using RimWorld;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Remplace en partie les relations amoureuses (désactivées pour les
    /// Sweepers, asexuels/aromantiques) par des liens sociaux propres à
    /// leur "famille" métaphorique : vérifie périodiquement, parmi les
    /// Sweepers de la colonie, si des paires suffisamment proches (opinion
    /// mutuelle élevée) peuvent nouer un lien "Voisin" (PM_Voisin), puis —
    /// pour des paires déjà Voisines et encore plus proches — la relation
    /// "famille choisie" (PM_ChosenFamily). Les deux PawnRelationDef sont
    /// calquées sur le vanilla "Bond", confirmé fonctionnel sans workerClass.
    /// </summary>
    public class GameComponent_SweeperBonds : GameComponent
    {
        private const int CheckIntervalTicks = 30000; // ~ une demi-journée
        private const float BondCheckChance = 0.15f;  // par vérification

        private const int VoisinOpinionThreshold = 20;
        private const int FamilyOpinionThreshold = 45;

        private bool hasStrippedStartingRelations = false;

        public GameComponent_SweeperBonds(Game game) { }

        public static void StripAllRelations(Pawn p)
        {
            if (p?.relations == null) return;
            List<DirectPawnRelation> toRemove = new List<DirectPawnRelation>(p.relations.DirectRelations);
            foreach (DirectPawnRelation rel in toRemove)
            {
                p.relations.RemoveDirectRelation(rel.def, rel.otherPawn);
            }
        }

        /// <summary>
        /// Retire toute prothèse/implant pré-existant qu'un Sweeper aurait
        /// pu recevoir via la génération vanilla normale (membres
        /// artificiels simulant une "vie passée") — un Sweeper ne devrait
        /// jamais démarrer avec ce genre d'équipement.
        /// </summary>
        public static void StripImplants(Pawn p)
        {
            if (p?.health?.hediffSet == null) return;
            try
            {
                List<Hediff> toRemove = new List<Hediff>();
                foreach (Hediff h in p.health.hediffSet.hediffs)
                {
                    if (h is Hediff_AddedPart || h is Hediff_Implant)
                        toRemove.Add(h);
                }
                foreach (Hediff h in toRemove)
                {
                    p.health.RemoveHediff(h);
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Nettoyage des prothèses de départ échoué : " + e.Message);
            }
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();

            // Nettoyage ponctuel au tout premier tick plutôt que dans
            // StartedNewGame() : ce dernier se déclenche trop tôt — avant
            // que les colons de départ ne soient réellement placés sur la
            // carte (Find.Maps/mapPawns étaient encore vides à ce moment,
            // donc le nettoyage ne faisait rien). Au premier tick de jeu,
            // les pawns sont garantis spawnés.
            if (!hasStrippedStartingRelations)
            {
                hasStrippedStartingRelations = true;
                StripStartingSweeperRelations();

                // Une fois les relations vanilla indésirables nettoyées, on
                // laisse la même logique normale (basée sur l'opinion
                // mutuelle) qu'en cours de partie une chance de s'appliquer
                // dès la création — si les Sweepers de départ s'entendent
                // déjà assez bien, Voisin/Famille choisie peuvent se former
                // immédiatement, sans attendre la première vérification
                // périodique à 30000 ticks.
                List<Pawn> startingSweepers = CollectColonySweepers();
                if (startingSweepers.Count >= 2)
                {
                    TryFormOneBond(startingSweepers);
                }
            }

            // Complétion passive : un pawn partiellement converti hors
            // Capsule (éjecté avant la fin) continue sa conversion tout
            // seul via HediffComp_ConversionProgress ; on vérifie ici,
            // périodiquement, si l'un d'eux a atteint 100% pour finaliser
            // — fait à part (pas dans le tick du hediff lui-même) pour ne
            // pas modifier sa propre liste de hediffs en cours d'itération.
            if (Find.TickManager.TicksGame % ConversionCompletionCheckTicks == 0)
            {
                CheckPassiveConversionCompletions();
            }

            if (Find.TickManager.TicksGame % CheckIntervalTicks != 0) return;
            if (Rand.Value > BondCheckChance) return;

            List<Pawn> sweepers = CollectColonySweepers();
            if (sweepers.Count < 2) return;

            TryFormOneBond(sweepers);
        }

        private const int ConversionCompletionCheckTicks = 2000;

        private void CheckPassiveConversionCompletions()
        {
            HediffDef hediffDef = DefDatabase<HediffDef>.GetNamedSilentFail("PM_ConversionProcess");
            if (hediffDef == null) return;

            foreach (Map map in Find.Maps)
            {
                foreach (Pawn p in new List<Pawn>(map.mapPawns.AllPawnsSpawned))
                {
                    if (p?.health?.hediffSet == null) continue;
                    // Toujours piloté directement par la Capsule tant qu'il
                    // y est contenu — pas de complétion passive à vérifier.
                    if (p.ParentHolder is Building_ConversionPod) continue;

                    Hediff h = p.health.hediffSet.GetFirstHediffOfDef(hediffDef);
                    if (h != null && h.Severity >= 1f)
                    {
                        ConversionUtils.FinalizeConversion(p);
                    }
                }
            }
        }

        /// <summary>
        /// Les Sweepers ne devraient jamais avoir de relation parent/enfant/
        /// grand-parent/partenaire/etc. générée automatiquement — ni au
        /// début de run, ni via la Chambre de création (déjà couvert par
        /// canGeneratePawnRelations=false côté Chambre, mais on nettoie ici
        /// aussi tous les Sweepers présents dès le début de partie, y
        /// compris les colons de départ configurés par le joueur).
        /// </summary>
        private void StripStartingSweeperRelations()
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                {
                    if (SweeperUtils.IsSweeper(p))
                        StripAllRelations(p);
                }
            }
        }

        private List<Pawn> CollectColonySweepers()
        {
            List<Pawn> result = new List<Pawn>();
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                {
                    if (SweeperUtils.IsSweeper(p))
                        result.Add(p);
                }
            }
            return result;
        }

        private void TryFormOneBond(List<Pawn> sweepers)
        {
            PawnRelationDef voisinDef = DefDatabase<PawnRelationDef>.GetNamedSilentFail("PM_Voisin");
            PawnRelationDef familyDef = DefDatabase<PawnRelationDef>.GetNamedSilentFail("PM_ChosenFamily");
            if (voisinDef == null || familyDef == null) return;

            for (int i = 0; i < sweepers.Count; i++)
            {
                for (int j = i + 1; j < sweepers.Count; j++)
                {
                    Pawn a = sweepers[i];
                    Pawn b = sweepers[j];
                    if (a?.relations == null || b?.relations == null) continue;

                    bool alreadyFamily = a.relations.DirectRelationExists(familyDef, b);
                    if (alreadyFamily) continue;

                    bool alreadyVoisin = a.relations.DirectRelationExists(voisinDef, b);

                    int opinionAB = a.relations.OpinionOf(b);
                    int opinionBA = b.relations.OpinionOf(a);
                    int mutual = System.Math.Min(opinionAB, opinionBA);

                    if (alreadyVoisin && mutual >= FamilyOpinionThreshold)
                    {
                        FormFamily(a, b, familyDef);
                        return;
                    }
                    if (!alreadyVoisin && mutual >= VoisinOpinionThreshold)
                    {
                        FormVoisin(a, b, voisinDef);
                        return;
                    }
                }
            }
        }

        private void FormVoisin(Pawn a, Pawn b, PawnRelationDef voisinDef)
        {
            a.relations.AddDirectRelation(voisinDef, b);

            Messages.Message(
                "PM_SweeperBond_Voisin".Translate(a.LabelShort, b.LabelShort),
                a, MessageTypeDefOf.PositiveEvent, historical: true);
        }

        private void FormFamily(Pawn a, Pawn b, PawnRelationDef familyDef)
        {
            a.relations.AddDirectRelation(familyDef, b);

            Messages.Message(
                "PM_SweeperBond_Family".Translate(a.LabelShort, b.LabelShort),
                a, MessageTypeDefOf.PositiveEvent, historical: true);
        }
    }
}
