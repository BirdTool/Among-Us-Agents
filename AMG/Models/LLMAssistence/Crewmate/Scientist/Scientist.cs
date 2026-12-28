using System.Collections.Generic;
using System.Linq;
using AMG.AI.Mind.LLMAgentBrain;
using AMG.Utilities;
using UnityEngine;

namespace AMG.Models.LLMAssistence.Crewmate
{
    public class ScientistChecks(int id, List<AMGPlayerData> AlivePlayers, List<AMGPlayerData> deadPlayers, List<AMGPlayerData> leftPlayers)
    {
        public int Id { get; } = id;
        public float CheckedAt { get; } = Utils.SecondsSinceShipStart.Value;
        public List<AMGPlayerData> AlivePlayers { get; } = AlivePlayers;
        public List<AMGPlayerData> DeadPlayers { get; } = deadPlayers;
        public List<AMGPlayerData> LeftPlayers { get; } = leftPlayers; // Left the game or died before this round
    }

    public sealed partial class ScientistAssistence(LLMAgentBrain brain) : LLMDefaultAssistence(brain)
    {
        public readonly List<ScientistChecks> LastChecks = [];

        public override void Update()
        {
            var role = GetScientistRole();
            var isVitalsOpened = IsVitalsOpen(role);
            var isOverrideUpdateActived = Brain.HasOverrideUpdate();

            if (isVitalsOpened && !isOverrideUpdateActived)
            {
                var closeIn = Time.time + 1f;

                Brain.SetOverrideUpdate(() =>
                {
                    if (Time.time >= closeIn)
                    {
                        LastChecks.Add(CreateCheck());
                        CloseVitals(role);
                        return true;
                    }
                    return false;
                });
            }

            base.Update();
        }

        private ScientistChecks CreateCheck()
        {
            var currentRoundDeadIds = (Utils.Round.CurrentRoundDeadBodies ?? [])
                .Select(b => b.PlayerId)
                .ToHashSet();

            List<AMGPlayerData> alivePlayers = [];
            List<AMGPlayerData> deadPlayers = [];
            List<AMGPlayerData> leftPlayers = [];

            foreach (var p in AMGPlayers.AllPlayers)
            {
                if (p.IsAlive)
                    alivePlayers.Add(p);
                else if (currentRoundDeadIds.Contains(p.PlayerId))
                    deadPlayers.Add(p);
                else
                    leftPlayers.Add(p);
            }

            return new ScientistChecks(LastChecks.Count + 1, alivePlayers, deadPlayers, leftPlayers);
        }
    }
}
