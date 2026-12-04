using Unity.Netcode;
using UnityEngine;

namespace Gape
{
    /// Spawns the networked world (the monster) whenever this machine becomes the host.
    public class GameBoot : MonoBehaviour
    {
        public GameObject WorldPrefab;    // NetworkObject + MonsterNet + MonsterRig + Gape model
        NetworkManager nm;

        void Start()
        {
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;
            nm = NetworkManager.Singleton;
            if (!nm) { Debug.LogError("[GAPE] No NetworkManager in the scene. Run GAPE > Build Everything."); return; }
            nm.OnServerStarted += OnServerStarted;
            if (nm.IsServer && !MonsterNet.I) OnServerStarted();
        }

        void OnDestroy() { if (nm) nm.OnServerStarted -= OnServerStarted; }

        void OnServerStarted()
        {
            if (!WorldPrefab) { Debug.LogError("[GAPE] GameBoot has no World prefab"); return; }
            var go = Instantiate(WorldPrefab);
            go.GetComponent<NetworkObject>().Spawn(true);
        }
    }
}
