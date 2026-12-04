using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace Gape
{
    /// Online play through Unity Multiplayer Services (Sessions over Relay). Offline the game still runs as an NGO host
    /// on 127.0.0.1, so the monster, effects and players go through one code path either way.
    public class SessionService : MonoBehaviour
    {
        public static SessionService I;
        public const int MaxPlayers = 6;

        public string Status { get; private set; } = "OFFLINE";
        public bool Busy { get; private set; }
        public ISession Session { get; private set; }
        public string Code => Session?.Code ?? "";
        public bool Online => Session != null;

        bool servicesReady;

        void Awake() { I = this; }

        void Start() { _ = StartLocal(); }

        async void OnApplicationQuit()
        {
            try { if (Session != null) await Session.LeaveAsync(); } catch (Exception) { }
        }

        // ---------- local (offline) host ----------
        public async Task StartLocal()
        {
            await Task.Yield();   // let every scene object finish Start (GameBoot hooks OnServerStarted there)
            var nm = NetworkManager.Singleton; if (!nm) { Status = "NO NETWORK MANAGER"; return; }
            await StopNetwork();
            var ut = nm.GetComponent<UnityTransport>();
            if (ut) ut.SetConnectionData("127.0.0.1", (ushort)UnityEngine.Random.Range(20000, 60000), "127.0.0.1");
            if (!nm.StartHost()) { Status = "LOCAL HOST FAILED"; return; }
            Status = "OFFLINE - SOLO";
        }

        static async Task StopNetwork()
        {
            var nm = NetworkManager.Singleton; if (!nm) return;
            if (nm.IsListening || nm.ShutdownInProgress) nm.Shutdown();
            float t = 0;
            while ((nm.IsListening || nm.ShutdownInProgress) && t < 5) { await Task.Yield(); t += Time.unscaledDeltaTime; }
        }

        // ---------- services ----------
        async Task<bool> EnsureServices()
        {
            if (servicesReady) return true;
            try
            {
                Status = "CONNECTING TO SERVICES...";
                if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
                servicesReady = true; return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[GAPE] Unity Services unavailable: " + e.Message);
                Status = "ONLINE UNAVAILABLE\nLINK A UNITY CLOUD PROJECT"; return false;
            }
        }

        SessionOptions Options(bool priv) => new SessionOptions { MaxPlayers = MaxPlayers, IsPrivate = priv, Name = "GAPE " + UnityEngine.Random.Range(1000, 9999) }.WithRelayNetwork();

        public void QuickJoin() => Run("FINDING A FOREST...", () => MultiplayerService.Instance.MatchmakeSessionAsync(new QuickJoinOptions { CreateSession = true, Timeout = TimeSpan.FromSeconds(5) }, Options(false)));
        public void CreatePrivate() => Run("OPENING A PRIVATE FOREST...", async () => (ISession)await MultiplayerService.Instance.CreateSessionAsync(Options(true)));
        public void JoinCode(string code)
        {
            code = (code ?? "").Trim().ToUpperInvariant();
            if (code.Length < 4) { Status = "TYPE A CODE FIRST"; Sfx.Play(S.Nope); return; }
            Run("JOINING " + code + "...", () => MultiplayerService.Instance.JoinSessionByCodeAsync(code));
        }

        async void Run(string what, Func<Task<ISession>> op)
        {
            if (Busy) return; Busy = true;
            try
            {
                if (!await EnsureServices()) return;
                if (Session != null) await LeaveInternal();
                Status = what;
                await StopNetwork();   // the session starts its own host or client
                try { Session = await op(); }
                catch (Exception e) { Debug.LogWarning("[GAPE] Session failed: " + e); Session = null; Status = "FAILED: " + Short(e.Message); await StartLocal(); Status = "FAILED: " + Short(e.Message); Sfx.Play(S.Nope); return; }
                Session.RemovedFromSession += OnRemoved;
                Session.Deleted += OnRemoved;
                Status = (Session.IsHost ? "HOSTING" : "JOINED") + "  CODE " + Session.Code;
                Sfx.Play(S.Click);
            }
            finally { Busy = false; }
        }

        public async void Leave()
        {
            if (Busy || Session == null) return; Busy = true;
            try { await LeaveInternal(); await StartLocal(); }
            finally { Busy = false; }
        }

        async Task LeaveInternal()
        {
            var s = Session; Session = null; if (s == null) return;
            s.RemovedFromSession -= OnRemoved; s.Deleted -= OnRemoved;
            try { await s.LeaveAsync(); } catch (Exception e) { Debug.LogWarning("[GAPE] Leave: " + e.Message); }
            await StopNetwork();
        }

        async void OnRemoved()
        {
            if (Busy) return;
            Session = null; Busy = true;
            try { await StopNetwork(); await StartLocal(); Status = "SESSION ENDED"; }
            finally { Busy = false; }
        }

        void Update()
        {   // a client whose host vanished drops back to its own forest
            var nm = NetworkManager.Singleton;
            if (!Busy && Session != null && nm && !nm.IsListening && !nm.ShutdownInProgress) OnRemoved();
        }

        static string Short(string m) { m = (m ?? "").ToUpperInvariant(); return m.Length > 40 ? m.Substring(0, 40) : m; }
    }
}
