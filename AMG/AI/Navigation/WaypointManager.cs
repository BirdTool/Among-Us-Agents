using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using AMG.AI.Tools;
using AMG.Utilities;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace AMG.AI.Navigation
{
    public class Waypoint
    {
        public Vector2 Position;
        public List<Waypoint> Neighbors = [];
        public List<Waypoint> GoldNeighbors = [];
        private int stuckHot = 0;

        public bool IsGold = false;

        public SystemTypes Room = SystemTypes.Hallway;

        public HashSet<SystemTypes> NeighborRooms = [];
        public SystemTypes? ClosestNeighborRoom = null;

        public void IncreaseStuckHot()
        {
            if (stuckHot < 0) return;

            stuckHot++;

            if (stuckHot >= 30)
            {
                stuckHot = -9999;

                if (HudManager.Instance == null || HudManager.Instance.gameObject == null) return;

                var waypointRecorder = HudManager.Instance.gameObject.GetComponent<WaypointRecorder>();
                if (waypointRecorder != null)
                {
                    waypointRecorder.RemoveNode(this);
                }
            }
        }
    }

    public static class WaypointManager
    {
        public static MapNames CurrentMap => (MapNames)Utils.GetCurrentMapID();

        public static List<Waypoint> AllWaypoints
        {
            get
            {
                if (!WaypointsByMap.ContainsKey(CurrentMap))
                    WaypointsByMap[CurrentMap] = [];
                return WaypointsByMap[CurrentMap];
            }
        }

        private static readonly Dictionary<MapNames, List<Waypoint>> WaypointsByMap = [];

        private const float ConnectionRadius = 0.68f;
        private const float GoldVisionMaxDistance = 100f;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static string GetJsonPath(MapNames map) => ModPaths.Data($"AI_{map}_Waypoints.json");

        private static string GetLegacyTxtPath(MapNames map) => ModPaths.Data($"AI_{map}_Waypoints.txt");
        public static List<WaypointData> ReadData(MapNames map)
        {
            string path = GetJsonPath(map);
            if (!File.Exists(path)) return [];

            try
            {
                return JsonSerializer.Deserialize<List<WaypointData>>(File.ReadAllText(path), JsonOptions) ?? [];
            }
            catch (Exception ex)
            {
                LogManager.LogError($"[AI Nav] Erro ao ler {path}: {ex.Message}");
                return null;
            }
        }

        public static bool WriteData(MapNames map, List<WaypointData> data)
        {
            string path = GetJsonPath(map);

            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(data, JsonOptions));
                File.Move(tmp, path, true);
                return true;
            }
            catch (Exception ex)
            {
                LogManager.LogError($"[AI Nav] Erro ao salvar {path}: {ex.Message}");
                return false;
            }
        }

        // maps whose waypoints already know their room (they all start as Hallway)
        private static readonly HashSet<MapNames> _roomsMapped = [];

        public static void LoadWaypoints()
        {
            if (AllWaypoints.Count > 0)
            {
                // The HUD can start before the ship exists: the waypoints are loaded, but with no ship there is no room
                // to map them to and every waypoint stays a Hallway (patrol finds no room, "walking to hallway" everywhere).
                // Called again when the ship starts, this is where they get their rooms.
                if (!_roomsMapped.Contains(CurrentMap) && ShipStatus.Instance?.AllRooms != null)
                {
                    MapWaypointsToRooms();
                    ComputeHallwayRoomAdjacency();
                }
                return;
            }

            if ((byte)CurrentMap == byte.MaxValue)
            {
                LogManager.LogWarning("[AI Nav] Mapa ainda desconhecido (255), waypoints não carregados. Será tentado de novo quando a nave iniciar.");
                return;
            }

            string jsonPath = GetJsonPath(CurrentMap);

            if (!File.Exists(jsonPath))
            {
                string txtPath = GetLegacyTxtPath(CurrentMap);
                if (!File.Exists(txtPath)) return;

                LogManager.LogDebug($"[AI Nav] JSON não encontrado, convertendo {txtPath}...");
                ConvertLegacyTxtToJson(CurrentMap);
            }

            var data = ReadData(CurrentMap);
            if (data == null) return;

            foreach (var wp in data)
            {
                AllWaypoints.Add(new Waypoint
                {
                    Position = new Vector2(wp.X, wp.Y),
                    IsGold = wp.IsGold
                });
            }

            int totalConnections = 0;

            for (int i = 0; i < AllWaypoints.Count; i++)
            {
                for (int j = i + 1; j < AllWaypoints.Count; j++)
                {
                    if (Vector2.Distance(AllWaypoints[i].Position, AllWaypoints[j].Position) <= ConnectionRadius)
                    {
                        AllWaypoints[i].Neighbors.Add(AllWaypoints[j]);
                        AllWaypoints[j].Neighbors.Add(AllWaypoints[i]);
                        totalConnections++;
                    }
                }
            }

            int goldConnections = BuildGoldVisionConnections();

            MapWaypointsToRooms();
            ComputeHallwayRoomAdjacency();

            LogManager.LogDebug($"[AI Nav] Malha gerada! {AllWaypoints.Count} Pontos, {totalConnections} Conexões normais e {goldConnections} Conexões gold (visão).");
        }

        private static int BuildGoldVisionConnections()
        {
            var goldPoints = AllWaypoints.FindAll(w => w.IsGold);
            int count = 0;

            for (int i = 0; i < goldPoints.Count; i++)
            {
                for (int j = i + 1; j < goldPoints.Count; j++)
                {
                    var a = goldPoints[i];
                    var b = goldPoints[j];

                    if (a.GoldNeighbors.Contains(b)) continue;

                    if (Utils.CanWalkToTarget(a.Position, b.Position, GoldVisionMaxDistance))
                    {
                        a.GoldNeighbors.Add(b);
                        b.GoldNeighbors.Add(a);
                        count++;
                    }
                }
            }

            return count;
        }

        public static void ConvertLegacyTxtToJson(MapNames map)
        {
            string txtPath = GetLegacyTxtPath(map);
            if (!File.Exists(txtPath)) return;

            var converted = new List<WaypointData>();

            foreach (string line in File.ReadAllLines(txtPath))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                string[] parts = line.Split('|');
                if (parts.Length < 3) continue;

                string cleanX = parts[1].Replace(',', '.');
                string cleanY = parts[2].Replace(',', '.');

                if (float.TryParse(cleanX, NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                    float.TryParse(cleanY, NumberStyles.Float, CultureInfo.InvariantCulture, out float y))
                {
                    converted.Add(new WaypointData { X = x, Y = y, IsGold = false });
                }
            }

            if (!WriteData(map, converted)) return;
            LogManager.LogDebug($"[AI Nav] Convertido {converted.Count} waypoints de TXT para JSON ({map}).");
        }

        public static void ConvertAllMapsToJson()
        {
            foreach (MapNames map in Enum.GetValues(typeof(MapNames)))
            {
                if (File.Exists(GetLegacyTxtPath(map)))
                    ConvertLegacyTxtToJson(map);
            }
        }

        public static void AppendWaypoint(WaypointData data)
        {
            var existing = ReadData(CurrentMap);
            if (existing == null) return; // unreadable file: never overwrite it

            existing.Add(data);
            WriteData(CurrentMap, existing);
        }

        public static void ComputeHallwayRoomAdjacency()
        {
            var visited = new HashSet<Waypoint>();

            foreach (var waypoint in AllWaypoints)
            {
                if (waypoint.Room != SystemTypes.Hallway || visited.Contains(waypoint)) continue;

                var segment = new List<Waypoint>();
                var queue = new Queue<Waypoint>();
                queue.Enqueue(waypoint);
                visited.Add(waypoint);

                while (queue.Count > 0)
                {
                    var current = queue.Dequeue();
                    segment.Add(current);

                    foreach (var neighbor in current.Neighbors)
                    {
                        if (neighbor.Room == SystemTypes.Hallway && visited.Add(neighbor))
                        {
                            queue.Enqueue(neighbor);
                        }
                    }
                }

                var neighborRooms = new HashSet<SystemTypes>();
                foreach (var point in segment)
                {
                    foreach (var neighbor in point.Neighbors)
                    {
                        if (neighbor.Room != SystemTypes.Hallway)
                        {
                            neighborRooms.Add(neighbor.Room);
                        }
                    }
                }

                foreach (var point in segment)
                {
                    point.NeighborRooms = neighborRooms;
                }
                
                foreach (var point in segment)
                {
                    point.ClosestNeighborRoom = FindClosestNonHallwayRoom(point);
                }

                LogManager.LogDebug($"[AI Nav] Corredor com {segment.Count} pontos faz fronteira com: {string.Join(", ", neighborRooms)}");
            }
        }

        private static SystemTypes? FindClosestNonHallwayRoom(Waypoint start)
        {
            var bestDist = new Dictionary<Waypoint, float> { [start] = 0f };
            var queue = new PriorityQueue<Waypoint, float>();
            queue.Enqueue(start, 0f);

            var closed = new HashSet<Waypoint>();

            while (queue.Count > 0)
            {
                queue.TryDequeue(out var current, out float currentDist);
                if (!closed.Add(current)) continue;

                if (current.Room != SystemTypes.Hallway)
                {
                    return current.Room;
                }

                foreach (var neighbor in current.Neighbors)
                {
                    float newDist = currentDist + Vector2.Distance(current.Position, neighbor.Position);

                    if (!bestDist.TryGetValue(neighbor, out float existing) || newDist < existing)
                    {
                        bestDist[neighbor] = newDist;
                        queue.Enqueue(neighbor, newDist);
                    }
                }
            }

            return null;
        }

        public static void MapWaypointsToRooms()
        {
            if (ShipStatus.Instance == null || ShipStatus.Instance.AllRooms == null) return;

            Dictionary<SystemTypes, int> pointsTracked = [];

            foreach (var room in ShipStatus.Instance.AllRooms)
            {
                if (room.roomArea == null)
                {
                    LogManager.LogError($"[AI Nav] Sala {room.RoomId} não tem uma área.");
                    continue;
                }

                foreach (var waypoint in AllWaypoints)
                {
                    if (room.roomArea.OverlapPoint(waypoint.Position))
                    {
                        waypoint.Room = room.RoomId;

                        if (!pointsTracked.ContainsKey(room.RoomId))
                            pointsTracked.Add(room.RoomId, 0);

                        pointsTracked[room.RoomId]++;
                    }
                }
            }

            LogManager.LogDebug($"[AI Nav] Todos os nós foram mapeados para suas respectivas salas!");

            foreach (var (room, count) in pointsTracked)
            {
                LogManager.LogDebug($"[AI Nav] Sala {room} tem {count} pontos.");
            }

            _roomsMapped.Add(CurrentMap);
        }
    }
}