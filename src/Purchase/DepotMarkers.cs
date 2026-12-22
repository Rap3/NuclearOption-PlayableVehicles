using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlayableVehicles
{
    internal static class DepotMarkers
    {
        private const float IconScale = 15f;
        private const float SpawnScreenScale = 2.2f;

        private static readonly Dictionary<UnitMapIcon, Image> _markers = new Dictionary<UnitMapIcon, Image>();
        private static readonly Dictionary<Faction, Sprite> _sprites = new Dictionary<Faction, Sprite>();
        private static readonly Dictionary<AirbaseMapIcon, Sprite> _airbaseOrigSprites = new Dictionary<AirbaseMapIcon, Sprite>();
        private static Sprite _groundDepotSprite;
        private static Sprite _landingShipSprite;
        private static Sprite _navalBaseSprite;
        private static Sprite _fobSprite;

        private static Sprite GroundDepotSprite(Faction faction) => _groundDepotSprite ?? (_groundDepotSprite = WeaponIcons.LoadSprite("GroundDepot_Icon.png")) ?? MarkerSprite(faction);
        private static Sprite LandingShipSprite(Faction faction) => _landingShipSprite ?? (_landingShipSprite = WeaponIcons.LoadSprite("LandingShip_Icon.png")) ?? MarkerSprite(faction);
        private static Sprite NavalBaseSprite() => _navalBaseSprite ?? (_navalBaseSprite = WeaponIcons.LoadSprite("NavalBase_Icon.png"));
        private static Sprite FobSprite(Faction faction) => _fobSprite ?? (_fobSprite = WeaponIcons.LoadSprite("Fob_Icon.png")) ?? MarkerSprite(faction);

        public static void Update(UnitMapIcon icon, VehicleDepot depot, float mapInverseScale)
        {
            FactionHQ hq = null;
            bool show = DynamicMap.mapMaximized && VehicleShop.Enabled && GameManager.GetLocalHQ(out hq)
                && VehicleShop.IsOwnDepot(depot, hq) && !hq.preventDonation;
            _markers.TryGetValue(icon, out Image marker);
            if (!show)
            {
                if (marker != null && marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
                return;
            }

            Sprite sprite = GroundDepotSprite(hq.faction);
            if (sprite == null || icon.iconImage == null) return;
            if (marker == null)
            {
                marker = Create(icon, sprite);
                _markers[icon] = marker;
            }
            if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);

            Transform iconTransform = icon.iconImage.transform;
            float optionsScale = SceneSingleton<MapOptions>.i != null ? SceneSingleton<MapOptions>.i.iconSize : 1f;
            bool button = SpawnScreen.GroundMode && SpawnScreen.Active;
            marker.raycastTarget = button;
            marker.transform.localPosition = iconTransform.localPosition;
            marker.transform.localScale = Vector3.one * (mapInverseScale * IconScale * optionsScale * (button ? SpawnScreenScale : 1f));
            marker.transform.eulerAngles = Vector3.zero;
            marker.color = icon.iconImage.color;
        }

        public static void UpdateLandingShip(UnitMapIcon icon, Ship ship, float mapInverseScale)
        {
            FactionHQ hq = null;
            bool show = DynamicMap.mapMaximized && VehicleShop.Enabled && SpawnScreen.GroundMode && SpawnScreen.Active
                && GameManager.GetLocalHQ(out hq) && ship != null && ship.NetworkHQ == hq && PurchasePoint.IsLandingShip(ship);
            _markers.TryGetValue(icon, out Image marker);
            if (!show)
            {
                if (marker != null && marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
                return;
            }

            if (icon.iconImage == null) return;
            icon.iconImage.transform.localScale *= 1.6f;

            Sprite sprite = LandingShipSprite(hq.faction);
            if (sprite == null) return;
            if (marker == null)
            {
                marker = Create(icon, sprite);
                _markers[icon] = marker;
            }
            if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);

            Transform iconTransform = icon.iconImage.transform;
            float optionsScale = SceneSingleton<MapOptions>.i != null ? SceneSingleton<MapOptions>.i.iconSize : 1f;
            float badgeScale = mapInverseScale * IconScale * optionsScale * 1.4f;
            marker.raycastTarget = true;
            marker.transform.localPosition = iconTransform.localPosition + new Vector3(0f, badgeScale * 0.9f, 0f);
            marker.transform.localScale = Vector3.one * badgeScale;
            marker.transform.eulerAngles = Vector3.zero;
            marker.color = icon.iconImage.color;
        }

        public static void UpdateFob(UnitMapIcon icon, Building building, float mapInverseScale)
        {
            FactionHQ hq = null;
            bool show = DynamicMap.mapMaximized && VehicleShop.Enabled && GameManager.GetLocalHQ(out hq)
                && building != null && building.NetworkHQ == hq && FobSystem.IsFob(building);
            _markers.TryGetValue(icon, out Image marker);
            if (!show)
            {
                if (marker != null && marker.gameObject.activeSelf) marker.gameObject.SetActive(false);
                return;
            }

            Sprite sprite = FobSprite(hq.faction);
            if (sprite == null || icon.iconImage == null) return;
            if (marker == null)
            {
                marker = Create(icon, sprite);
                _markers[icon] = marker;
            }
            if (!marker.gameObject.activeSelf) marker.gameObject.SetActive(true);

            Transform iconTransform = icon.iconImage.transform;
            float optionsScale = SceneSingleton<MapOptions>.i != null ? SceneSingleton<MapOptions>.i.iconSize : 1f;
            bool button = SpawnScreen.GroundMode && SpawnScreen.Active;
            marker.raycastTarget = button;
            marker.transform.localPosition = iconTransform.localPosition;
            marker.transform.localScale = Vector3.one * (mapInverseScale * IconScale * optionsScale * (button ? SpawnScreenScale : 1.15f));
            marker.transform.eulerAngles = Vector3.zero;
            marker.color = icon.iconImage.color;
        }

        public static void UpdateNavalBase(AirbaseMapIcon icon)
        {
            if (icon == null || icon.iconImage == null) return;
            bool naval = SpawnScreen.NavalMode && SpawnScreen.Active;
            if (naval && icon.iconImage.enabled)
            {
                Sprite navalSprite = NavalBaseSprite();
                if (navalSprite == null) return;
                if (!_airbaseOrigSprites.ContainsKey(icon)) _airbaseOrigSprites[icon] = icon.iconImage.sprite;
                if (icon.iconImage.sprite != navalSprite) icon.iconImage.sprite = navalSprite;
            }
            else if (_airbaseOrigSprites.TryGetValue(icon, out Sprite orig) && orig != null && icon.iconImage.sprite != orig)
            {
                icon.iconImage.sprite = orig;
            }
        }

        private static Image Create(UnitMapIcon icon, Sprite sprite)
        {
            var go = new GameObject("PlayableVehicles_DepotMarker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var rect = (RectTransform)go.transform;
            Transform iconTransform = icon.iconImage.transform;
            rect.SetParent(iconTransform.parent, false);
            rect.SetSiblingIndex(iconTransform.GetSiblingIndex() + 1);
            var source = (RectTransform)icon.iconImage.transform;
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.one;

            Image image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.material = icon.iconImage.material;
            image.raycastTarget = false;
            go.AddComponent<DepotMarkerButton>().Icon = icon;
            return image;
        }

        private static Sprite MarkerSprite(Faction faction)
        {
            if (faction == null) return null;
            if (_sprites.TryGetValue(faction, out Sprite cached)) return cached;

            Sprite sprite = null;
            foreach (Faction.ConvoyGroup group in faction.GetConvoyGroups())
            {
                foreach (Faction.ConvoyUnit unit in group.Constituents)
                {
                    if (sprite == null && unit?.Type is VehicleDefinition vehicle && vehicle.vehicleType == VehicleType.MBT) sprite = vehicle.mapIcon;
                }
            }
            if (sprite == null && VehicleShop.Catalog != null)
            {
                foreach (VehicleDefinition vehicle in VehicleShop.Catalog)
                {
                    if (sprite == null && vehicle != null && vehicle.vehicleType == VehicleType.MBT) sprite = vehicle.mapIcon;
                }
            }
            _sprites[faction] = sprite;
            return sprite;
        }

        private sealed class DepotMarkerButton : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
        {
            public UnitMapIcon Icon;

            public void OnPointerClick(PointerEventData eventData)
            {
                if (eventData.button != PointerEventData.InputButton.Left || Icon == null) return;
                VehicleDepot depot = PurchasePoint.DepotOf(Icon.unit);
                if (depot != null) SpawnScreen.SelectDepot(depot);
                else if (Icon.unit is Ship ship) SpawnScreen.SelectLandingShip(ship);
                else if (Icon.unit is Building building) SpawnScreen.SelectFob(building);
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                if (Icon != null) { DynamicMap single = SceneSingleton<DynamicMap>.i; if (single != null) single.DisplayTooltip(Icon); }
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                { DynamicMap single = SceneSingleton<DynamicMap>.i; if (single != null) single.HideTooltip(); }
            }
        }

        public static void Reset()
        {
            _markers.Clear();
            _airbaseOrigSprites.Clear();
        }

        public static void Prune()
        {
            if (_markers.Count == 0) return;
            List<UnitMapIcon> dead = null;
            foreach (KeyValuePair<UnitMapIcon, Image> pair in _markers)
            {
                if (pair.Key == null || pair.Value == null) (dead ??= new List<UnitMapIcon>()).Add(pair.Key);
            }
            if (dead == null) return;
            foreach (UnitMapIcon icon in dead)
            {
                Image marker = _markers[icon];
                if (marker != null) Object.Destroy(marker.gameObject);
                _markers.Remove(icon);
            }
        }
    }
}
