using System;
using System.IO;
using Grimgrave.Core;
using UnityEngine;
using VelNet;

namespace Grimgrave.Net
{
    /// <summary>
    /// Two-player online play over VelNet. Lives across scenes once the player turns online play on.
    ///
    /// The Trooper's machine is the host: it runs the whole simulation (waves, enemies, combat, gold) and sends
    /// a snapshot of it to the Commander ten times a second. The Commander's machine only displays that
    /// snapshot on the war map and sends its orders back, which the host carries out.
    ///
    /// Pairing: both players join one room and keep sending a small "hello" with the role they picked, so each
    /// side always knows the other's choice. A role the partner already holds can't be picked; if both pick the
    /// same role at the same moment, the player with the higher VelNet id gives it up.
    /// </summary>
    public sealed class NetSession : MonoBehaviour
    {
        public const string Host = "velnet-demo.ugavel.com";
        // Port 5000 on this host runs an older VelNet server whose login reply this VelNet version can't read;
        // 5002 runs the matching (version 2) server.
        public const int Port = 5002;
        public const string AppName = "Grimgrave";
        public const string RoomName = "grimgrave-scarlet";

        /// <summary>How often each side tells the other it's still there.</summary>
        private const float HelloInterval = 1f;
        /// <summary>A partner silent for this long is treated as gone (crashed, headset asleep, network lost).</summary>
        private const float PartnerTimeout = 10f;
        /// <summary>Connecting or joining for longer than this counts as a failure.</summary>
        private const float ConnectTimeout = 10f;
        /// <summary>Wait between attempts to reach the server.</summary>
        private const float RetryInterval = 5f;

        public enum Status
        {
            Connecting,
            Joining,
            WaitingForPartner,
            PartnerHere,
            Failed
        }

        // Message types (first byte of every custom message).
        internal const byte MsgHello = 1;
        internal const byte MsgStart = 2;
        internal const byte MsgCommand = 3;
        internal const byte MsgSnapshot = 4;
        internal const byte MsgRestartRequest = 5;
        internal const byte MsgLeftMatch = 6;
        internal const byte MsgHeartbeat = 7;
        internal const byte MsgRoomFull = 8;
        /// <summary>From the table tracker on the laptop: where the physical pieces are.</summary>
        internal const byte MsgPieces = 9;
        /// <summary>To the table tracker: where the towers are, so its preview can show where pieces belong.</summary>
        internal const byte MsgSites = 10;

        public static NetSession Instance { get; private set; }

        /// <summary>True while a two-player match is being played online.</summary>
        public static bool InMatch => Instance != null && Instance.inMatch;
        /// <summary>The Trooper's machine in an online match: runs the simulation.</summary>
        public static bool IsHost => InMatch && GameSession.LocalRole == PlayerRole.Trooper;
        /// <summary>The Commander's machine in an online match: mirrors the host and sends orders.</summary>
        public static bool IsReplica => InMatch && GameSession.LocalRole == PlayerRole.Commander;
        /// <summary>The wave seed both machines use, so they generate identical wave plans.</summary>
        public static int MatchSeed { get; private set; }

        public Status CurrentStatus { get; private set; } = Status.Connecting;
        public PlayerRole? ChosenRole { get; private set; }
        public PlayerRole? PartnerRole { get; private set; }
        public bool HasPartner => partnerId != -1;

        /// <summary>Raised whenever the lobby status text should change.</summary>
        public event Action Changed;
        /// <summary>Raised on the host when the partner sent a command.</summary>
        public static event Action<BinaryReader> CommandReceived;
        /// <summary>Raised on the replica when a snapshot arrived.</summary>
        public static event Action<BinaryReader> SnapshotReceived;
        /// <summary>Raised when the partner leaves (or is lost) during a match.</summary>
        public static event Action PartnerLeft;
        /// <summary>Raised when the table tracker sent piece positions (the whole message, type byte included).</summary>
        public static event Action<byte[]> TrackerDataReceived;

        /// <summary>
        /// Connected only to hear the table tracker, during an offline game with the AI: never pairs with anyone.
        /// </summary>
        public bool TrackingOnly { get; private set; }

        private int partnerId = -1;
        private bool inMatch;
        private VelNetManager velNet;
        private float statusSince;
        private float lastHeard;
        private float helloTimer;
        /// <summary>Restarting VelNet reports a disconnect of its own; ignore those until this time.</summary>
        private float ignoreLostUntil;
        /// <summary>A one-off message for the player (partner left, role taken...). Cleared when they pick a role.</summary>
        private string notice;

        // ---- Lifetime ---------------------------------------------------------------------------

        public static NetSession GoOnline(bool trackingOnly = false)
        {
            if (Instance != null) return Instance;
            var go = new GameObject("Net Session");
            go.SetActive(false); // VelNetManager connects in OnEnable, so set the server first.
            DontDestroyOnLoad(go);
            var session = go.AddComponent<NetSession>();
            session.TrackingOnly = trackingOnly;
            session.velNet = go.AddComponent<VelNetManager>();
            session.velNet.host = Host;
            session.velNet.port = Port;
            session.velNet.autoLogin = false;
            // NetSession retries on its own (VelNet only reconnects after a connection that once worked).
            session.velNet.autoReconnect = false;
            // VelNet only fills this when a scene loads. We create it after the menu scene loaded, and it throws
            // when a player joins or the room's master changes if this is still null, so the two players never
            // learn about each other.
            session.velNet.sceneObjects = Array.Empty<NetworkObject>();
            Instance = session;
            session.Subscribe();
            session.statusSince = Time.unscaledTime;
            go.SetActive(true);
            return session;
        }

        public static void GoOffline()
        {
            if (Instance == null) return;
            Instance.Unsubscribe();
            Destroy(Instance.gameObject);
            Instance = null;
        }

        private void Subscribe()
        {
            VelNetManager.OnConnectedToServer += HandleConnected;
            VelNetManager.OnFailedToConnectToServer += HandleConnectionLost;
            VelNetManager.OnDisconnectedFromServer += HandleConnectionLost;
            VelNetManager.OnLoggedIn += HandleLoggedIn;
            VelNetManager.OnJoinedRoom += HandleJoinedRoom;
            VelNetManager.OnPlayerJoined += HandlePlayerJoined;
            VelNetManager.OnPlayerLeft += HandlePlayerLeft;
            VelNetManager.CustomMessageReceived += HandleMessage;
        }

        private void Unsubscribe()
        {
            VelNetManager.OnConnectedToServer -= HandleConnected;
            VelNetManager.OnFailedToConnectToServer -= HandleConnectionLost;
            VelNetManager.OnDisconnectedFromServer -= HandleConnectionLost;
            VelNetManager.OnLoggedIn -= HandleLoggedIn;
            VelNetManager.OnJoinedRoom -= HandleJoinedRoom;
            VelNetManager.OnPlayerJoined -= HandlePlayerJoined;
            VelNetManager.OnPlayerLeft -= HandlePlayerLeft;
            VelNetManager.CustomMessageReceived -= HandleMessage;
        }

        private void OnDestroy()
        {
            Unsubscribe();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            float now = Time.unscaledTime;

            // Stuck connecting or joining: give up on this attempt.
            if ((CurrentStatus == Status.Connecting || CurrentStatus == Status.Joining) && now - statusSince > ConnectTimeout)
            {
                Debug.LogWarning("[Grimgrave] Timed out reaching the VelNet server.");
                SetStatus(Status.Failed);
            }

            // Not connected: try again every few seconds by restarting VelNet (it connects in OnEnable).
            if (CurrentStatus == Status.Failed && now - statusSince > RetryInterval)
            {
                ignoreLostUntil = now + 1f;
                velNet.enabled = false;
                velNet.enabled = true;
                SetStatus(Status.Connecting);
                return;
            }

            if (!VelNetManager.InRoom || TrackingOnly) return;

            // Keep telling the other side we're here (and which role we picked). Repeating it means a lost or
            // early message can't leave the two players waiting forever.
            helloTimer -= Time.unscaledDeltaTime;
            if (helloTimer <= 0f)
            {
                helloTimer = HelloInterval;
                if (inMatch) Send(new[] { MsgHeartbeat });
                else SendHello(false);
            }

            if (HasPartner && now - lastHeard > PartnerTimeout)
            {
                Debug.LogWarning("[Grimgrave] Lost contact with the partner.");
                DropPartner("Lost contact with your partner.");
            }
        }

        // ---- Connection -------------------------------------------------------------------------

        private void HandleConnected()
        {
            SetStatus(Status.Joining);
            // A unique id per launch, so two copies on one computer count as two players.
            VelNetManager.Login(AppName, SystemInfo.deviceUniqueIdentifier + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        }

        private void HandleConnectionLost()
        {
            if (CurrentStatus == Status.Failed || Time.unscaledTime < ignoreLostUntil) return;
            bool hadPartner = HasPartner || inMatch;
            DropPartner(hadPartner ? "Lost the connection to the server." : null);
            SetStatus(Status.Failed);
        }

        private void HandleLoggedIn() => VelNetManager.JoinRoom(RoomName);

        private void HandleJoinedRoom(string room)
        {
            SetStatus(Status.WaitingForPartner);
            helloTimer = 0f; // say hello on the next frame
        }

        private void HandlePlayerJoined(VelNetPlayer player, bool alreadyInRoom)
        {
            if (player == null || player.isLocal || TrackingOnly) return;
            SendHello(false);
        }

        private void HandlePlayerLeft(VelNetPlayer player)
        {
            if (player == null || player.userid != partnerId) return;
            DropPartner("Your partner left.");
        }

        /// <summary>Forgets the partner. Mid-match this ends the match for this machine.</summary>
        private void DropPartner(string reason)
        {
            partnerId = -1;
            PartnerRole = null;
            if (reason != null) notice = reason;
            if (CurrentStatus == Status.PartnerHere) CurrentStatus = Status.WaitingForPartner;
            if (inMatch)
            {
                inMatch = false;
                try
                {
                    PartnerLeft?.Invoke();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
            Changed?.Invoke();
        }

        private static int LocalId => VelNetManager.LocalPlayer?.userid ?? -1;

        // ---- Lobby ------------------------------------------------------------------------------

        /// <summary>
        /// Picks a role from the main menu. The match starts once the partner has picked the other one.
        /// Picking the role you already have un-picks it.
        /// </summary>
        public void ChooseRole(PlayerRole role)
        {
            if (inMatch) return;
            if (ChosenRole == role)
            {
                ChosenRole = null;
            }
            else if (PartnerRole == role)
            {
                notice = $"Your partner is already the {Name(role)}. Pick the {Name(Other(role))}.";
                Changed?.Invoke();
                return;
            }
            else
            {
                ChosenRole = role;
            }
            notice = null;
            SendHello(false);
            Changed?.Invoke();
            TryStart();
        }

        public string Describe()
        {
            string text = DescribeStatus();
            return notice != null ? notice + "\n" + text : text;
        }

        private string DescribeStatus()
        {
            switch (CurrentStatus)
            {
                case Status.Connecting: return "Connecting to the server...";
                case Status.Joining: return "Joining the room...";
                case Status.Failed: return "Can't reach the server. Retrying...";
                case Status.WaitingForPartner:
                    return ChosenRole.HasValue
                        ? $"You are the {Name(ChosenRole.Value)}. Waiting for your partner to come online..."
                        : "Online. Pick a role while you wait for your partner.";
            }

            if (!PartnerRole.HasValue)
                return ChosenRole.HasValue ? $"You are the {Name(ChosenRole.Value)}. Waiting for your partner to pick..." : "Partner connected. Pick a role.";
            if (!ChosenRole.HasValue) return $"Your partner is the {Name(PartnerRole.Value)}. Pick the {Name(Other(PartnerRole.Value))}.";
            if (ChosenRole == PartnerRole) return "Sorting out who gets which role...";
            return "Starting...";
        }

        private static string Name(PlayerRole role) => role == PlayerRole.Commander ? "Watcher" : "Keeper";
        private static PlayerRole Other(PlayerRole role) => role == PlayerRole.Commander ? PlayerRole.Trooper : PlayerRole.Commander;

        private void TryStart()
        {
            // The host (Trooper) decides when the match starts and picks the wave seed.
            if (inMatch || !HasPartner || ChosenRole != PlayerRole.Trooper || PartnerRole != PlayerRole.Commander) return;
            StartMatch(UnityEngine.Random.Range(1, int.MaxValue));
        }

        private void StartMatch(int seed)
        {
            if (ChosenRole == PlayerRole.Trooper)
            {
                using var stream = new MemoryStream();
                using var writer = new BinaryWriter(stream);
                writer.Write(MsgStart);
                writer.Write(seed);
                Send(stream.ToArray());
            }
            MatchSeed = seed;
            inMatch = true;
            notice = null;
            lastHeard = Time.unscaledTime; // loading the scene can take a moment; don't count it as silence
            GameSession.StartGame(ChosenRole.Value);
        }

        /// <summary>"Rise again" in an online match: the host restarts both machines with a new seed.</summary>
        public void RequestRestart()
        {
            if (ChosenRole == PlayerRole.Trooper && PartnerRole == PlayerRole.Commander && HasPartner)
            {
                StartMatch(UnityEngine.Random.Range(1, int.MaxValue));
                return;
            }
            Send(new[] { MsgRestartRequest });
        }

        /// <summary>Back to the main menu: stay connected, but end the match for both players.</summary>
        public void LeaveMatch()
        {
            if (inMatch) Send(new[] { MsgLeftMatch });
            inMatch = false;
            ChosenRole = null;
            SendHello(false); // so the partner's menu knows this player has no role yet
            Changed?.Invoke();
        }

        // ---- Messages ---------------------------------------------------------------------------

        private void SendHello(bool isReply)
        {
            Send(new[] { MsgHello, (byte)(ChosenRole.HasValue ? (int)ChosenRole.Value + 1 : 0), (byte)(isReply ? 1 : 0) });
        }

        internal static void Send(byte[] data)
        {
            if (Instance == null || !VelNetManager.InRoom) return;
            try
            {
                VelNetManager.SendCustomMessage(data, false, true);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private void HandleMessage(int senderId, byte[] data)
        {
            if (data == null || data.Length == 0 || senderId == LocalId) return;
            try
            {
                Receive(senderId, data);
            }
            catch (Exception e)
            {
                // A bad message must never take the connection down with it.
                Debug.LogError($"[Grimgrave] Could not handle network message {data[0]} from {senderId}: {e}");
            }
        }

        private void Receive(int senderId, byte[] data)
        {
            byte type = data[0];

            // The table tracker isn't a player: accept its messages from whoever sends them.
            if (type == MsgPieces)
            {
                TrackerDataReceived?.Invoke(data);
                return;
            }
            if (type == MsgSites || TrackingOnly) return;

            if (type == MsgRoomFull)
            {
                if (data.Length >= 5 && BitConverter.ToInt32(data, 1) == LocalId)
                {
                    notice = "Two players are already in the room. Wait for them to finish.";
                    Changed?.Invoke();
                }
                return;
            }

            // Already paired with someone else: tell a third player the room is taken, ignore everything else.
            if (HasPartner && senderId != partnerId)
            {
                if (type == MsgHello)
                {
                    var full = new byte[5];
                    full[0] = MsgRoomFull;
                    BitConverter.GetBytes(senderId).CopyTo(full, 1);
                    Send(full);
                }
                return;
            }

            if (type == MsgHello)
            {
                HandleHello(senderId, data);
                return;
            }

            // Everything below comes from the partner only.
            if (senderId != partnerId) return;
            lastHeard = Time.unscaledTime;

            switch (type)
            {
                case MsgStart:
                    if (data.Length < 5) break;
                    // While already in a match this is "Rise again": the host has restarted and we follow it.
                    if (ChosenRole != PlayerRole.Commander)
                    {
                        // Out of step (we un-picked at the same moment): tell the host to carry on with the AI.
                        Send(new[] { MsgLeftMatch });
                        break;
                    }
                    StartMatch(BitConverter.ToInt32(data, 1));
                    break;

                case MsgRestartRequest:
                    // Only from the game-over screen: a second press arriving after the restart must not restart again.
                    if (ChosenRole == PlayerRole.Trooper && inMatch && Game.Manager != null && Game.Manager.Phase == GamePhase.GameOver)
                        RequestRestart();
                    break;

                case MsgLeftMatch:
                    PartnerRole = null;
                    if (inMatch) notice = "Your partner left the match.";
                    Changed?.Invoke();
                    if (!inMatch) break;
                    inMatch = false;
                    PartnerLeft?.Invoke();
                    break;

                case MsgCommand:
                    if (!IsHost) break;
                    Dispatch(data, CommandReceived);
                    break;

                case MsgSnapshot:
                    if (!IsReplica) break;
                    Dispatch(data, SnapshotReceived);
                    break;
            }
        }

        private void HandleHello(int senderId, byte[] data)
        {
            if (data.Length < 3) return;
            bool isNewPartner = partnerId != senderId;
            partnerId = senderId;
            lastHeard = Time.unscaledTime;
            PartnerRole = data[1] == 0 ? (PlayerRole?)null : (PlayerRole)(data[1] - 1);
            if (isNewPartner && notice != null && notice.StartsWith("Two players")) notice = null;
            CurrentStatus = Status.PartnerHere;

            // Both picked the same role at the same moment: the higher id gives it up.
            if (!inMatch && ChosenRole.HasValue && ChosenRole == PartnerRole && LocalId > senderId)
            {
                notice = $"Your partner picked the {Name(ChosenRole.Value)} first. Pick the {Name(Other(ChosenRole.Value))}.";
                ChosenRole = null;
                SendHello(false);
            }
            else if (isNewPartner && data[2] == 0)
            {
                SendHello(true);
            }

            Changed?.Invoke();
            TryStart();
        }

        private static void Dispatch(byte[] data, Action<BinaryReader> handler)
        {
            if (handler == null) return;
            using var reader = new BinaryReader(new MemoryStream(data, 1, data.Length - 1));
            try
            {
                handler(reader);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private void SetStatus(Status status)
        {
            CurrentStatus = status;
            statusSince = Time.unscaledTime;
            Changed?.Invoke();
        }
    }
}
