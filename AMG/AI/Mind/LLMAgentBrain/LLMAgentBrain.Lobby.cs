using System.Collections.Generic;
using AMG.AI.Navigation;
using AMG.Utilities;
using UnityEngine;

namespace AMG.AI.Mind.LLMAgentBrain
{
    public partial class LLMAgentBrain
    {
        private const float LOBBY_IDLE_MIN_TIME = 1.5f;
        private const float LOBBY_IDLE_MAX_TIME = 4.5f;
        private const float LOBBY_WANDER_MIN_TIME = 4.5f;
        private const float LOBBY_WANDER_MAX_TIME = 11.0f;

        private const float LOBBY_WALL_LOOKAHEAD = 0.4f;
        private const float LOBBY_MIN_CLEARANCE = 1.2f;
        private const float LOBBY_SEGMENT_MIN_DIST = 2.0f;
        private const float LOBBY_SEGMENT_MAX_DIST = 5.5f;

        private const float LOBBY_STUCK_DISTANCE = 0.35f;
        private const float LOBBY_STUCK_TIME = 1.2f;

        private const float LOBBY_HOST_PLAYERS_TO_START = 0.8f; // minimum percentage of player, wait LOBBY_HOST_START_WAIT_TIME to start unless its 100% full
        private const float LOBBY_HOST_START_WAIT_TIME = 12f;

        private bool _isWandering;
        private float _wanderEndTime;
        private float _nextIdleActionTime = float.MinValue;

        private float _currentAngle;
        private bool _hasCurrentDirection;

        private Vector2 _lastPosition;
        private float _lastPositionChange;
        private float _lobbyStartTargetTime = -1f;

        private void OnLobbyUpdate()
        {
            if (_isWandering)
            {
                UpdateIntelligentWandering();
            }
            else if (Time.time >= _nextIdleActionTime)
            {
                StartIntelligentWandering();
            }

            if (Utils.IsRealHost())
            {
                HandleHostLobbyStart();
            }

            if (_chatService == null) InstanceLlmChatService();
            _chatService.Update();
        }

        private void StartIntelligentWandering()
        {
            _isWandering = true;
            _hasCurrentDirection = false;
            _wanderEndTime = Time.time + Utils.GetRandomFloat(LOBBY_WANDER_MIN_TIME, LOBBY_WANDER_MAX_TIME);

            if (!ContinueWandering())
            {
                StopWandering();
            }
        }

        private void UpdateIntelligentWandering()
        {
            if (Time.time >= _wanderEndTime)
            {
                StopWandering();
                return;
            }

            if (HasPath)
            {
                if (Pathfinder.GetStraightDistance(Vector2Position, _lastPosition) >= LOBBY_STUCK_DISTANCE)
                {
                    _lastPosition = Vector2Position;
                    _lastPositionChange = Time.time;
                }

                Vector2 forwardDir = AngleToVector(_currentAngle);
                bool wallOrObjectAhead = !Utils.CanWalkToTarget(
                    Vector2Position,
                    Vector2Position + forwardDir * LOBBY_WALL_LOOKAHEAD,
                    LOBBY_WALL_LOOKAHEAD
                );

                bool isStuck = Time.time > _lastPositionChange + LOBBY_STUCK_TIME;

                if (wallOrObjectAhead || isStuck)
                {
                    if (!ContinueWandering())
                        StopWandering();
                    return;
                }

                ProcessPath();
            }
            else
            {
                if (!ContinueWandering())
                {
                    StopWandering();
                }
            }
        }

        private bool ContinueWandering()
        {
            if (TryPickWanderPath(out var path, out float chosenAngle))
            {
                _currentAngle = chosenAngle;
                _hasCurrentDirection = true;
                _lastPosition = Vector2Position;
                _lastPositionChange = Time.time;
                CommandGoToPath(path);
                return true;
            }

            return false;
        }

        private void StopWandering()
        {
            _isWandering = false;
            _hasCurrentDirection = false;
            ResetPath();
            _nextIdleActionTime = Time.time + Utils.GetRandomFloat(LOBBY_IDLE_MIN_TIME, LOBBY_IDLE_MAX_TIME);
        }

        private bool TryPickWanderPath(out List<Waypoint> bestPath, out float chosenAngle)
        {
            bestPath = null;
            chosenAngle = _currentAngle;

            if (!_hasCurrentDirection)
            {
                for (int i = 0; i < 8; i++)
                {
                    float candidate = Utils.GetRandomFloat(0f, 360f);
                    if (TryBuildStraightPath(candidate, out bestPath))
                    {
                        chosenAngle = candidate;
                        return true;
                    }
                }
                return false;
            }

            bool preferSidesFirst = Utils.ExecuteProbability(0.2f);

            if (preferSidesFirst)
            {
                if (TrySideAngles(out bestPath, out chosenAngle)) return true;
                if (TryForwardAngles(out bestPath, out chosenAngle)) return true;
            }
            else
            {
                if (TryForwardAngles(out bestPath, out chosenAngle)) return true;
                if (TrySideAngles(out bestPath, out chosenAngle)) return true;
            }

            return TryBackwardAngles(out bestPath, out chosenAngle);
        }

        private bool TryForwardAngles(out List<Waypoint> path, out float chosenAngle)
        {
            float[] offsets =
            [
                0f,
                Utils.GetRandomFloat(-35f, -10f),
                Utils.GetRandomFloat(10f, 35f)
            ];

            return TryCandidateOffsets(offsets, out path, out chosenAngle);
        }

        private bool TrySideAngles(out List<Waypoint> path, out float chosenAngle)
        {
            float left = Utils.GetRandomFloat(-110f, -45f);
            float right = Utils.GetRandomFloat(45f, 110f);

            float[] offsets = Utils.ExecuteProbability(0.5f)
                ? [left, right, -90f, 90f]
                : [right, left, 90f, -90f];

            return TryCandidateOffsets(offsets, out path, out chosenAngle);
        }

        private bool TryBackwardAngles(out List<Waypoint> path, out float chosenAngle)
        {
            float[] offsets =
            [
                Utils.GetRandomFloat(135f, 225f),
                180f,
                Utils.GetRandomFloat(115f, 245f)
            ];

            return TryCandidateOffsets(offsets, out path, out chosenAngle);
        }

        private bool TryCandidateOffsets(float[] offsets, out List<Waypoint> path, out float chosenAngle)
        {
            foreach (float offset in offsets)
            {
                float candidate = Mathf.Repeat(_currentAngle + offset, 360f);
                if (TryBuildStraightPath(candidate, out path))
                {
                    chosenAngle = candidate;
                    return true;
                }
            }

            path = null;
            chosenAngle = _currentAngle;
            return false;
        }

        private bool TryBuildStraightPath(float angle, out List<Waypoint> path)
        {
            path = null;
            Vector2 dir = AngleToVector(angle);

            if (!Utils.CanWalkToTarget(Vector2Position, Vector2Position + dir * LOBBY_MIN_CLEARANCE, LOBBY_MIN_CLEARANCE))
                return false;

            float distance = Utils.GetRandomFloat(LOBBY_SEGMENT_MIN_DIST, LOBBY_SEGMENT_MAX_DIST);
            var candidatePath = Pathfinder.FindStraightPath(Vector2Position, Vector2Position + dir * distance, out float _);

            if (candidatePath != null && candidatePath.Count > 0)
            {
                path = candidatePath;
                return true;
            }

            return false;
        }

        private static Vector2 AngleToVector(float angleDegrees)
        {
            float rad = angleDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        }

        private void HandleHostLobbyStart()
        {
            if (GameStartManager.Instance == null || GameOptionsManager.Instance == null || GameData.Instance == null)
                return;

            if (GameStartManager.Instance.startState != GameStartManager.StartingStates.NotStarting)
            {
                _lobbyStartTargetTime = -1f;
                return;
            }

            int maxPlayers = GameOptionsManager.Instance.CurrentGameOptions.MaxPlayers;
            int currentPlayers = PlayerControl.AllPlayerControls.Count;

            if (currentPlayers < GameStartManager.Instance.MinPlayers || currentPlayers != GameData.Instance.PlayerCount)
            {
                _lobbyStartTargetTime = -1f;
                return;
            }

            if (currentPlayers >= maxPlayers)
            {
                _lobbyStartTargetTime = -1f;
                GameStartManager.Instance.BeginGame();
                return;
            }

            int requiredPlayers = Mathf.CeilToInt(maxPlayers * LOBBY_HOST_PLAYERS_TO_START);

            if (currentPlayers >= requiredPlayers)
            {
                if (_lobbyStartTargetTime < 0f)
                {
                    _lobbyStartTargetTime = Time.time + LOBBY_HOST_START_WAIT_TIME;
                }
                else if (Time.time >= _lobbyStartTargetTime)
                {
                    _lobbyStartTargetTime = -1f;
                    GameStartManager.Instance.BeginGame();
                }
            }
            else
            {
                _lobbyStartTargetTime = -1f;
            }
        }
    }
}