using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ClassicMinimap
{
    internal sealed class SceneMarkers
    {
        private readonly List<MapMarker> markers;
        private readonly Exploration map;
        private readonly HashSet<int> structures = new HashSet<int>();
        private readonly HashSet<int> shops = new HashSet<int>();

        public SceneMarkers(Exploration map, List<MapMarker> markers)
        {
            this.map = map;
            this.markers = markers;
        }

        public void Collect()
        {
            markers.Clear();
            Add(Managers.kingdom.castle, MarkerKind.Kingdom, "K");
            foreach (Portal portal in Object.FindObjectsOfType<Portal>()) Add(portal.gameObject, MarkerKind.Portal, "P");
            foreach (Merchant merchant in Object.FindObjectsOfType<Merchant>()) Add(merchant.gameObject, MarkerKind.Merchant, null);
            foreach (Chest chest in Object.FindObjectsOfType<Chest>()) Add(chest.gameObject, MarkerKind.Chest, null);

            // Recruitable characters retain their camp reference until they
            // are promoted or removed. Count the live characters, including zero.
            var beggars = new Dictionary<BeggarCamp, int>();
            foreach (Beggar beggar in Object.FindObjectsOfType<Beggar>())
            {
                if (beggar == null || !beggar.enabled || !beggar.gameObject.activeInHierarchy || beggar.camp == null)
                    continue;
                Character character = beggar.GetComponent<Character>();
                if (character != null && character.isGrabbed) continue;
                int count;
                beggars.TryGetValue(beggar.camp, out count);
                beggars[beggar.camp] = count + 1;
            }
            foreach (BeggarCamp camp in Object.FindObjectsOfType<BeggarCamp>())
            {
                int count;
                beggars.TryGetValue(camp, out count);
                Add(camp.gameObject, MarkerKind.Camp, count.ToString(CultureInfo.InvariantCulture));
            }

            // A queued building is inactive; its detached scaffolding points
            // to the real target, including the target upgrade tier.
            foreach (Scaffolding scaffold in Object.FindObjectsOfType<Scaffolding>())
                if (scaffold.building != null)
                {
                    AddStructure(scaffold.building);
                    AddShop(scaffold.building);
                }
            foreach (Tower tower in Object.FindObjectsOfType<Tower>()) AddStructure(tower.gameObject);
            foreach (Wall wall in Object.FindObjectsOfType<Wall>()) AddStructure(wall.gameObject);
            foreach (Farmhouse farm in Object.FindObjectsOfType<Farmhouse>()) AddStructure(farm.gameObject);
            foreach (PayableUpgrade upgrade in Object.FindObjectsOfType<PayableUpgrade>())
            {
                // Wall foundations, wrecks and farm sites may carry only the upgrade
                // component. The actual next prefab determines the site category.
                if (!AddStructure(upgrade.gameObject) && upgrade.nextPrefab != null)
                    AddSite(upgrade.gameObject, upgrade.nextPrefab);
            }
            foreach (PayableShop shop in Object.FindObjectsOfType<PayableShop>()) AddShop(shop.gameObject);
            foreach (PayableShield shop in Object.FindObjectsOfType<PayableShield>()) AddShop(shop.gameObject);
            foreach (PayableWorkshop shop in Object.FindObjectsOfType<PayableWorkshop>()) AddShop(shop.gameObject);
        }

        private void Add(GameObject item, MarkerKind kind, string label)
        {
            if (item == null || !item.activeInHierarchy) return;
            float x = item.transform.position.x;
            if (map.IsRevealed(x)) markers.Add(new MapMarker(x, kind, MarkerState.Built, 1, label));
        }

        private static bool StructureType(GameObject item, out MarkerKind kind, out int level)
        {
            Tower tower = item.GetComponent<Tower>();
            if (tower != null)
            {
                kind = MarkerKind.Tower;
                level = tower.level;
                return true;
            }
            Wall wall = item.GetComponent<Wall>();
            if (wall != null)
            {
                kind = MarkerKind.Wall;
                level = wall.level;
                return true;
            }
            Farmhouse farm = item.GetComponent<Farmhouse>();
            if (farm != null)
            {
                kind = MarkerKind.Farm;
                level = farm.level;
                return true;
            }
            kind = MarkerKind.Tower;
            level = 0;
            return false;
        }

        private bool AddStructure(GameObject item)
        {
            MarkerKind kind;
            int level;
            if (item == null || !StructureType(item, out kind, out level)) return false;
            if (!structures.Add(item.GetInstanceID())) return true;

            WorkableBuilding work = item.GetComponent<WorkableBuilding>();
            Damageable damageable = item.GetComponent<Damageable>();
            MarkerState state = MarkerState.Built;
            if (level <= 0 || (damageable != null && damageable.isDead)) state = MarkerState.Empty;
            else if (work != null && work.underConstruction) state = MarkerState.Building;

            float x = item.transform.position.x;
            if (map.IsRevealed(x)) AddStructureMarker(new MapMarker(x, kind, state, level, null));
            return true;
        }

        private void AddSite(GameObject site, GameObject target)
        {
            MarkerKind kind;
            int level;
            if (!StructureType(target, out kind, out level)) return;
            if (!structures.Add(site.GetInstanceID())) return;
            float x = site.transform.position.x;
            if (!map.IsRevealed(x)) return;
            // An ordinary unbuilt site has no completed level; a wreck
            // retains the tier of the building the game offers to rebuild.
            bool wreck = site.name.IndexOf("wreck", StringComparison.OrdinalIgnoreCase) >= 0;
            AddStructureMarker(new MapMarker(x, kind, MarkerState.Empty, wreck ? level : 1, null));
        }

        private void AddStructureMarker(MapMarker marker)
        {
            // A prefab upgrade swaps the object at precisely the same location.
            // During the frame in which both objects exist, prefer the queued
            // target, then the current building, over the old placeholder.
            for (int i = 0; i < markers.Count; i++)
            {
                MapMarker other = markers[i];
                if (other.Kind != marker.Kind || Math.Abs(other.X - marker.X) > .001f) continue;
                if (Priority(marker.State) > Priority(other.State) ||
                    (marker.State == other.State && marker.Level > other.Level))
                    markers[i] = marker;
                return;
            }
            markers.Add(marker);
        }

        private static int Priority(MarkerState state)
        {
            return state == MarkerState.Building ? 2 : state == MarkerState.Built ? 1 : 0;
        }

        private void AddShop(GameObject item)
        {
            if (item == null || !shops.Add(item.GetInstanceID())) return;
            PayableShop shop = item.GetComponent<PayableShop>();
            string role;
            if (item.GetComponent<PayableShield>() != null) role = "S";
            else if (item.GetComponent<PayableWorkshop>() != null) role = "C";
            else if (shop != null)
            {
                string name = (item.name + " " + item.tag + " " +
                    (shop.itemPrefab == null ? "" : shop.itemPrefab.name)).ToLowerInvariant();
                if (name.Contains("scythe")) role = "F";
                else if (name.Contains("hammer")) role = "B";
                else if (name.Contains("bow")) role = "A";
                else if (name.Contains("shield")) role = "S";
                else role = "?";
            }
            else return;

            WorkableBuilding work = item.GetComponent<WorkableBuilding>();
            MarkerState state = work != null && work.underConstruction ? MarkerState.Building : MarkerState.Built;
            float x = item.transform.position.x;
            if (map.IsRevealed(x)) markers.Add(new MapMarker(x, MarkerKind.Shop, state, 1, role));
        }
    }
}
