// This file is compiled only into an isolated live-test plugin, never a release.
#if MINIMAP_LIVE_TEST
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ClassicMinimap
{
    internal static class LiveMarkerTest
    {
        private static float nextPoll;

        internal static void Tick(Exploration map)
        {
            if (Time.realtimeSinceStartup < nextPoll) return;
            nextPoll = Time.realtimeSinceStartup + .25f;
            string path = Path.Combine(Application.persistentDataPath, "classic-minimap-test-command.txt");
            if (!File.Exists(path)) return;
            try
            {
                string[] command = File.ReadAllText(path).Trim().Split(' ');
                File.Delete(path);
                switch (command[0])
                {
                    case "snapshot": Snapshot(map); break;
                    case "reveal-all":
                        map.Reveal(map.Left, map.Right);
                        Snapshot(map);
                        break;
                    case "queue":
                        Queue(map, command[1], Int32.Parse(command[2]));
                        break;
                    case "complete":
                        Complete(map, command[1]);
                        break;
                    case "destroy-wall":
                        DestroyWall(map);
                        break;
                    case "recruit":
                        Recruit(map);
                        break;
                    case "spawn-beggar":
                        SpawnBeggar(map);
                        break;
                    default: throw new ArgumentException("Unknown test command");
                }
            }
            catch (Exception error) { Debug.LogError("[LiveMarkerTest] " + error); }
        }

        private static int Tier(GameObject item, string kind)
        {
            if (kind == "Tower")
            {
                Tower tower = item.GetComponent<Tower>();
                return tower == null ? -1 : tower.level;
            }
            if (kind == "Wall")
            {
                Wall wall = item.GetComponent<Wall>();
                return wall == null ? -1 : wall.level;
            }
            Farmhouse farm = item.GetComponent<Farmhouse>();
            return farm == null ? -1 : farm.level;
        }

        private static void RevealSite(Exploration map, GameObject item)
        {
            float x = item.transform.position.x;
            map.Reveal(x - 3f, x + 3f);
        }

        private static float Distance(GameObject item)
        {
            return Mathf.Abs(item.transform.position.x - Managers.kingdom.player.transform.position.x);
        }

        private static void Queue(Exploration map, string kind, int tier)
        {
            PayableUpgrade nearest = null;
            float distance = float.MaxValue;
            foreach (PayableUpgrade upgrade in Object.FindObjectsOfType<PayableUpgrade>())
            {
                if (upgrade.nextPrefab == null || Tier(upgrade.nextPrefab, kind) != tier) continue;
                float candidate = Distance(upgrade.gameObject);
                if (candidate >= distance) continue;
                nearest = upgrade;
                distance = candidate;
            }
            if (nearest == null) throw new InvalidOperationException("No upgrade for " + kind + " " + tier);
            RevealSite(map, nearest.gameObject);
            Debug.Log("[LiveMarkerTest] QUEUE " + nearest.name + " -> " + nearest.nextPrefab.name +
                " x=" + nearest.transform.position.x);
            nearest.Upgrade();
        }

        private static void Complete(Exploration map, string kind)
        {
            foreach (Scaffolding scaffold in Object.FindObjectsOfType<Scaffolding>())
            {
                if (scaffold.building == null || Tier(scaffold.building, kind) < 1) continue;
                WorkableBuilding construction = scaffold.building.GetComponent<WorkableBuilding>();
                if (construction == null || !construction.underConstruction) continue;
                RevealSite(map, scaffold.building);
                Debug.Log("[LiveMarkerTest] COMPLETE " + scaffold.building.name + " x=" + scaffold.building.transform.position.x);
                construction.CompleteConstruction();
                return;
            }
            throw new InvalidOperationException("No queued " + kind);
        }

        private static void DestroyWall(Exploration map)
        {
            foreach (Wall wall in Object.FindObjectsOfType<Wall>())
            {
                if (wall.level < 1) continue;
                Damageable damage = wall.GetComponent<Damageable>();
                if (damage == null || damage.isDead) continue;
                RevealSite(map, wall.gameObject);
                Debug.Log("[LiveMarkerTest] DESTROY " + wall.name + " x=" + wall.transform.position.x);
                damage.invulnerable = false;
                damage.ReceiveDamage(damage.hitPoints + 100, Managers.kingdom.player.gameObject, damage.damagedBy);
                return;
            }
            throw new InvalidOperationException("No built wall");
        }

        private static void Recruit(Exploration map)
        {
            foreach (Beggar beggar in Object.FindObjectsOfType<Beggar>())
            {
                if (beggar.camp == null || !beggar.isActiveAndEnabled) continue;
                Character character = beggar.GetComponent<Character>();
                if (character == null || character.isGrabbed) continue;
                RevealSite(map, beggar.camp.gameObject);
                Debug.Log("[LiveMarkerTest] RECRUIT camp x=" + beggar.camp.transform.position.x);
                character.Promote("Peasant");
                return;
            }
            throw new InvalidOperationException("No available camp beggar");
        }

        private static void SpawnBeggar(Exploration map)
        {
            foreach (BeggarCamp camp in Object.FindObjectsOfType<BeggarCamp>())
            {
                int count = 0;
                foreach (Beggar beggar in Object.FindObjectsOfType<Beggar>())
                    if (beggar.camp == camp && beggar.isActiveAndEnabled) count++;
                if (count >= camp.maxBeggars) continue;
                RevealSite(map, camp.gameObject);
                Debug.Log("[LiveMarkerTest] SPAWN camp x=" + camp.transform.position.x);
                typeof(BeggarCamp).GetMethod("SpawnBeggar", BindingFlags.Instance | BindingFlags.Public |
                    BindingFlags.NonPublic).Invoke(camp, null);
                return;
            }
            throw new InvalidOperationException("No camp with room for a beggar");
        }

        private static void Snapshot(Exploration map)
        {
            var markers = new List<MapMarker>();
            new SceneMarkers(map, markers).Collect();
            Debug.Log("[LiveMarkerTest] SNAPSHOT " + markers.Count + " markers");
            foreach (MapMarker marker in markers)
                Debug.Log("[LiveMarkerTest] " + marker.Kind + " " + marker.State + " level=" + marker.Level +
                    " x=" + marker.X + " label=" + marker.Label);
            var layout = new MarkerLayout(markers, map, 360f, 14f);
            Debug.Log("[LiveMarkerTest] LAYOUT " + layout.Items.Count + " markers in " + layout.LaneBottoms.Count + " lanes");
        }
    }
}
#endif
