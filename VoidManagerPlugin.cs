using VoidManager;
using VoidManager.MPModChecks;

namespace VoidCrewSlotCycle
{
    // Lists the mod in Void Manager (F5) and marks the session as a session mod, per the Void Crew modding guidelines.
    public class PayloadShelfCycleVoidPlugin : VoidPlugin
    {
        public override MultiplayerType MPType => MultiplayerType.Session;
        public override string Author => "Aalnius";
        public override string Description => "Cycle payloads from launcher shelf slots into the launch slot.";
    }
}
