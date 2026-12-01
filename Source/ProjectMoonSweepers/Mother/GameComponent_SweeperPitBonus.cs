using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Vérifie périodiquement les Sweepers physiquement présents dans une
    /// Fosse Sweeper (PM_SweeperPit_*) et leur accorde des pensées de moral
    /// bonus selon les conditions réunies : obscurité (même heuristique
    /// jour/nuit que ThoughtWorker_OutdoorsDaytime, déjà éprouvée dans ce
    /// mod, plutôt qu'une détection de luminosité au tile jamais testée
    /// ici) et présence d'un Voisin/Famille choisie partageant la même
    /// fosse. Le confort/repos de base est déjà géré nativement par
    /// Building_Bed — ceci ne fait qu'ajouter le bonus social/thématique
    /// propre aux Sweepers.
    ///
    /// Détection par POSITION (le pawn se trouve sur une case occupée par
    /// une Fosse) plutôt que par une API "lit"/"occupants actuels" du type
    /// Building_Bed dont le nom exact n'est pas confirmé — plus robuste.
    /// </summary>
    public class GameComponent_SweeperPitBonus : GameComponent
    {
        private const int CheckIntervalTicks = 2000;
        private const int DayStartHour = 7;
        private const int DayEndHour = 18;

        public GameComponent_SweeperPitBonus(Game game) { }

        private const float LowComfortThreshold = 0.4f;

        /// <summary>
        /// Un Sweeper inactif dont le confort est bas et qui a une Fosse/un
        /// Nid assigné(e) s'y rend de lui-même — sur le même principe que
        /// la recherche de repos vanilla, mais déclenché par le confort
        /// plutôt que par le besoin de sommeil (désactivé/peu pertinent
        /// pour les Sweepers).
        /// </summary>
        private void CheckIdleSweepersSeekComfort()
        {
            foreach (Map map in Find.Maps)
            {
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                {
                    if (!SweeperUtils.IsSweeper(p)) continue;
                    if (p.Drafted || p.Downed || p.InMentalState) continue;
                    if (p.needs?.comfort == null) continue;
                    if (p.needs.comfort.CurLevel >= LowComfortThreshold) continue;

                    // Inactif : pas de job en cours, ou seulement en train
                    // d'errer/attendre sans but précis.
                    bool isIdle = p.CurJob == null
                        || p.CurJob.def == JobDefOf.Wait_Wander
                        || p.CurJob.def == JobDefOf.Wait;
                    if (!isIdle) continue;

                    Building_Bed ownedBed = p.ownership?.OwnedBed;
                    if (!(ownedBed is Building_SweeperPit pit)) continue;

                    IntVec3 freeCell = IntVec3.Invalid;
                    foreach (IntVec3 cell in pit.OccupiedRect().Cells)
                    {
                        if (map.reservationManager.CanReserve(p, cell))
                        {
                            freeCell = cell;
                            break;
                        }
                    }
                    if (!freeCell.IsValid) continue; // fosse pleine pour l'instant

                    try
                    {
                        JobDef relaxJob = DefDatabase<JobDef>.GetNamedSilentFail("PM_SweeperPitRelax");
                        if (relaxJob == null) continue;
                        Job job = JobMaker.MakeJob(relaxJob, freeCell, pit);
                        p.jobs.StartJob(job, JobCondition.InterruptForced);
                    }
                    catch (System.Exception e)
                    {
                        Log.Warning($"[ProjectMoon Sweepers] Échec de l'envoi de {p.LabelShort} vers sa Fosse/son Nid : {e.Message}");
                    }
                }
            }
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            if (Find.TickManager.TicksGame % CheckIntervalTicks != 0) return;

            CheckIdleSweepersSeekComfort();

            ThoughtDef darkThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("PM_SweeperPit_Dark");
            ThoughtDef sharedThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("PM_SweeperPit_SharedWithLoved");
            ThoughtDef motherThought = DefDatabase<ThoughtDef>.GetNamedSilentFail("PM_SweeperPit_MotherPresent");
            if (darkThought == null && sharedThought == null && motherThought == null) return;

            PawnRelationDef voisinDef = DefDatabase<PawnRelationDef>.GetNamedSilentFail("PM_Voisin");
            PawnRelationDef familyDef = DefDatabase<PawnRelationDef>.GetNamedSilentFail("PM_ChosenFamily");

            foreach (Map map in Find.Maps)
            {
                List<Building_SweeperPit> pits = FindPits(map);
                if (pits.Count == 0) continue;

                foreach (Building_SweeperPit pit in pits)
                {
                    List<Pawn> occupantSweepers = FindSweepersOnPit(map, pit);
                    if (occupantSweepers.Count == 0) continue;

                    bool isDark = darkThought != null && IsDarkPeriod(occupantSweepers[0]);
                    bool motherPresent = motherThought != null && IsMotherInSameRoom(map, pit);

                    foreach (Pawn p in occupantSweepers)
                    {
                        if (p.needs?.mood?.thoughts?.memories == null) continue;

                        if (isDark)
                        {
                            p.needs.mood.thoughts.memories.TryGainMemory(darkThought);
                        }

                        if (motherPresent)
                        {
                            p.needs.mood.thoughts.memories.TryGainMemory(motherThought);
                        }

                        if (sharedThought != null && (voisinDef != null || familyDef != null))
                        {
                            foreach (Pawn other in occupantSweepers)
                            {
                                if (other == p) continue;
                                bool related =
                                    (voisinDef != null && p.relations.DirectRelationExists(voisinDef, other))
                                    || (familyDef != null && p.relations.DirectRelationExists(familyDef, other));
                                if (related)
                                {
                                    p.needs.mood.thoughts.memories.TryGainMemory(sharedThought, other);
                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }

        private bool IsDarkPeriod(Pawn p)
        {
            // Même heuristique jour/nuit que ThoughtWorker_OutdoorsDaytime
            // (déjà éprouvée dans ce mod) — évite de dépendre d'une API de
            // luminosité au tile jamais testée ici.
            int hour = GenLocalDate.HourOfDay(p);
            return hour < DayStartHour || hour >= DayEndHour;
        }

        private bool IsMotherInSameRoom(Map map, Building_SweeperPit pit)
        {
            Room room = pit.GetRoom();
            if (room == null) return false;

            foreach (IntVec3 cell in room.Cells)
            {
                List<Thing> thingsHere = map.thingGrid.ThingsListAt(cell);
                for (int i = 0; i < thingsHere.Count; i++)
                {
                    if (thingsHere[i]?.def?.defName == "PM_Mother")
                        return true;
                }
            }
            return false;
        }

        private List<Building_SweeperPit> FindPits(Map map)
        {
            List<Building_SweeperPit> result = new List<Building_SweeperPit>();
            List<Thing> things = map.listerThings.AllThings;
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i] is Building_SweeperPit pit && pit.Spawned)
                    result.Add(pit);
            }
            return result;
        }

        private List<Pawn> FindSweepersOnPit(Map map, Building_SweeperPit pit)
        {
            List<Pawn> result = new List<Pawn>();
            foreach (IntVec3 cell in pit.OccupiedRect().Cells)
            {
                List<Thing> thingsHere = map.thingGrid.ThingsListAt(cell);
                for (int i = 0; i < thingsHere.Count; i++)
                {
                    if (thingsHere[i] is Pawn p && SweeperUtils.IsSweeper(p) && !result.Contains(p))
                        result.Add(p);
                }
            }
            return result;
        }
    }
}
