using UnityEngine;

namespace SteamEngineer
{
    public enum StageRouteType { MainRoute, OptionalRewardRoute }
    public enum StageRouteAccessType { None, SpecialAction, Passive }

    /// <summary>
    /// Marks an authored route section inside a chunk. Optional reward sections are excluded
    /// from the main-route reachability graph and declare their equipment-specific access.
    /// </summary>
    public sealed class StageRouteDefinition : MonoBehaviour
    {
        public StageRouteType routeType = StageRouteType.MainRoute;
        public Transform entry;
        public Transform exit;
        public AreaData requiredArea;
        public EquipmentData requiredEquipment;
        public StageRouteAccessType requiredAccess;
        [TextArea] public string rewardDescription;

        public bool IsValid(out string reason)
        {
            reason = null;
            if (routeType == StageRouteType.MainRoute)
            {
                if (requiredArea != null || requiredEquipment != null || requiredAccess != StageRouteAccessType.None)
                { reason = "MAIN_ROUTE_HAS_GEAR_REQUIREMENT"; return false; }
                return true;
            }

            if (entry == null || exit == null) { reason = "OPTIONAL_ROUTE_CONNECTOR_MISSING"; return false; }
            if (entry == exit) { reason = "OPTIONAL_ROUTE_CONNECTORS_IDENTICAL"; return false; }
            if (requiredArea == null || requiredEquipment == null || requiredEquipment.sourceArea != requiredArea)
            { reason = "OPTIONAL_ROUTE_AREA_EQUIPMENT_MISMATCH"; return false; }
            if (string.IsNullOrWhiteSpace(rewardDescription)) { reason = "OPTIONAL_ROUTE_REWARD_MISSING"; return false; }

            bool hasAccess = requiredAccess == StageRouteAccessType.SpecialAction
                ? requiredEquipment.ability != null
                : requiredAccess == StageRouteAccessType.Passive && requiredEquipment.passive != null;
            if (!hasAccess) { reason = "OPTIONAL_ROUTE_ACCESS_REQUIREMENT_INVALID"; return false; }
            return true;
        }

        public bool IsEquipmentEquipped(RunState run)
        {
            if (routeType == StageRouteType.MainRoute) return true;
            if (run == null || requiredEquipment == null) return false;
            for (int i = 0; i < RunState.Slots; i++)
                if (run.equipped[i] == requiredEquipment) return true;
            return false;
        }
    }
}
