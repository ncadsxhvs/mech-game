using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Mech
{
    /// <summary>
    /// Online rooms. One pilot hosts: their game holds the room, keeps the score and decides every hit. The
    /// others join with the room's code. Everything goes through Unity Relay over secure web sockets, so the
    /// game in a browser can play with the game on a desktop.
    /// Lives for as long as the pilot is in a room, across every scene.
    /// </summary>
    public sealed class MechNet : MonoBehaviour
    {
        /// <summary>Games of another version are turned away, since they would not agree on anything.</summary>
        public static string Protocol => "aimless-mech-net-4/" + Application.version;

        public const string DefaultNameKey = "mech.pilotName";
        /// <summary>Where the name is kept. Tests keep theirs elsewhere, so they never touch the pilot's own.</summary>
        public static string NameKey = DefaultNameKey;
        public const int MaxNameLength = 16;

        public static MechNet Instance { get; private set; }

        /// <summary>This game is in an online room.</summary>
        public static bool InRoom => Instance != null && Instance.Room != null;

        /// <summary>This game holds the room.</summary>
        public static bool IsHost => InRoom && Instance._network != null && Instance._network.IsHost;

        /// <summary>
        /// Why the last room was left, when it was not the pilot's own choice: the host closed it, the
        /// connection was lost, a code was wrong. Shown on the online page, then cleared.
        /// </summary>
        public static string LastMessage { get; set; }

        /// <summary>
        /// The name given with <c>-pilot</c> on the command line, which holds for this run only until the pilot
        /// types another. Two copies of the game on one machine share their saved name, so a test setup names
        /// each copy this way.
        /// </summary>
        static string s_NameForThisRun = CleanName(MechCommandLine.Value("-pilot"));

        /// <summary>Reads the command line again, as a test that changes it needs.</summary>
        public static void ReadNameFromCommandLine() => s_NameForThisRun = CleanName(MechCommandLine.Value("-pilot"));

        /// <summary>The pilot's name in rooms. Kept between runs, unless one was given for this run.</summary>
        public static string PilotName
        {
            get
            {
                if (!string.IsNullOrEmpty(s_NameForThisRun)) return s_NameForThisRun;
                string name = CleanName(PlayerPrefs.GetString(NameKey, string.Empty));
                if (name.Length > 0) return name;
                // A pilot who never gave a name gets one, and keeps it.
                name = MechText.T("PILOT") + " " + UnityEngine.Random.Range(100, 1000);
                PlayerPrefs.SetString(NameKey, name);
                return name;
            }
            set
            {
                s_NameForThisRun = null;
                PlayerPrefs.SetString(NameKey, CleanName(value));
                PlayerPrefs.Save();
            }
        }

        /// <summary>A name as it is shown: letters, digits and spaces, at most <see cref="MaxNameLength"/>.</summary>
        public static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            var clean = new StringBuilder();
            foreach (char c in name.Trim())
            {
                if (clean.Length >= MaxNameLength) break;
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_') clean.Append(c);
            }

            return clean.ToString().Trim();
        }

        public MechRoom Room { get; private set; }

        /// <summary>The code others type to join. Empty for a room on a direct connection.</summary>
        public string JoinCode { get; private set; } = string.Empty;

        /// <summary>Working on a room: signing in, making it or joining it.</summary>
        public bool Busy { get; private set; }

        /// <summary>What is going on, for the online page.</summary>
        public string Status { get; private set; } = string.Empty;

        /// <summary>This game's connection, as the host counts them.</summary>
        public long LocalId => _network != null ? (long)_network.LocalClientId : -1;

        /// <summary>The seat this game's pilot sits in, or -1.</summary>
        public int MySeat => Room != null ? Room.SeatOf(LocalId) : -1;

        /// <summary>The room, the status or the connection changed.</summary>
        public static event Action Changed;

        // Messages. The host's game hears every one and passes on what the others need.
        internal const string RoomMessage = "mech.room";
        internal const string HelloMessage = "mech.hello";
        internal const string SeatMessage = "mech.seat";
        internal const string LoadoutMessage = "mech.loadout";
        internal const string SlipMessage = "mech.slip";
        internal const string SideMessage = "mech.side";

        NetworkManager _network;
        UnityTransport _transport;
        bool _leaving;
        int _loadedBattle = -1;
        readonly Dictionary<string, Action<ulong, FastBufferReader>> _handlers =
            new Dictionary<string, Action<ulong, FastBufferReader>>();

        static Task s_Services;
        static MechNet s_Closing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = null;
            LastMessage = null;
            Changed = null;
            s_Services = null;
            s_Closing = null;
        }

        static MechNet Create()
        {
            if (Instance != null) return Instance;
            // A room that is still closing goes at once: there is only ever one connection.
            if (s_Closing != null) s_Closing.ShutNow();
            var host = new GameObject("MechNet");
            DontDestroyOnLoad(host);
            host.SetActive(false);
            var net = host.AddComponent<MechNet>();
            net._transport = host.AddComponent<UnityTransport>();
            // A host that crashes or drops off the network is given up on after this long.
            net._transport.DisconnectTimeoutMS = 10000;
            net._network = host.AddComponent<NetworkManager>();
            net._network.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = net._transport,
                ConnectionApproval = true,
                EnableSceneManagement = false,
                ConnectionData = Encoding.UTF8.GetBytes(Protocol),
                TickRate = 30,
                ClientConnectionBufferTimeout = 15,
            };
            host.SetActive(true);
            Instance = net;
            return net;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void Say(string status)
        {
            Status = status;
            Changed?.Invoke();
        }

        // ---- Making and joining a room ----

        /// <summary>Makes a room on Unity Relay and sits the pilot in it.</summary>
        public static async void Host(MechLoadoutChoice loadout)
        {
            MechNet net = Create();
            if (net.Busy || InRoom) return;
            net.Busy = true;
            try
            {
                net.Say(MechText.T("Signing in..."));
                await SignIn();
                net.Say(MechText.T("Making a room..."));
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(MechRoom.SeatCount - 1);
                string code = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
                net._transport.UseWebSockets = true;
                net._transport.SetRelayServerData(allocation.ToRelayServerData("wss"));
                net.JoinCode = code;
                Debug.Log($"Online: room {code} made");
                net.StartHosting(loadout);
            }
            catch (Exception e)
            {
                net.Fail(Explain(e));
            }
            finally
            {
                net.Busy = false;
                Changed?.Invoke();
            }
        }

        /// <summary>Joins the room with a code.</summary>
        public static async void Join(string code, MechLoadoutChoice loadout)
        {
            code = (code ?? string.Empty).Trim().ToUpperInvariant();
            if (code.Length == 0)
            {
                LastMessage = MechText.T("Type the code of the room first.");
                Changed?.Invoke();
                return;
            }

            MechNet net = Create();
            if (net.Busy || InRoom) return;
            net.Busy = true;
            try
            {
                net.Say(MechText.T("Signing in..."));
                await SignIn();
                net.Say(MechText.T("Finding the room..."));
                JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(code);
                net._transport.UseWebSockets = true;
                net._transport.SetRelayServerData(allocation.ToRelayServerData("wss"));
                net.JoinCode = code;
                net.StartJoining(loadout);
            }
            catch (Exception e)
            {
                net.Fail(Explain(e));
            }
            finally
            {
                net.Busy = false;
                Changed?.Invoke();
            }
        }

        /// <summary>A room on a direct connection, without Relay: on one machine or a local network.</summary>
        public static void HostDirect(ushort port, MechLoadoutChoice loadout)
        {
            MechNet net = Create();
            if (net.Busy || InRoom) return;
            net._transport.UseWebSockets = false;
            net._transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            net.JoinCode = string.Empty;
            net.StartHosting(loadout);
        }

        public static void JoinDirect(string address, ushort port, MechLoadoutChoice loadout)
        {
            MechNet net = Create();
            if (net.Busy || InRoom) return;
            net._transport.UseWebSockets = false;
            net._transport.SetConnectionData(address, port);
            net.JoinCode = string.Empty;
            net.StartJoining(loadout);
        }

        static async Task SignIn()
        {
            if (s_Services == null || s_Services.IsFaulted)
            {
                // Each run of the game signs in as a fresh guest, so two tabs of one browser are two pilots.
                var options = new InitializationOptions();
                options.SetProfile("g" + Guid.NewGuid().ToString("N").Substring(0, 12));
                s_Services = UnityServices.InitializeAsync(options);
            }

            await s_Services;
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        static string Explain(Exception e)
        {
            Debug.LogWarning($"Online: {e}");
            string text = e.Message ?? string.Empty;
            if (text.IndexOf("join code", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0)
                return MechText.T("There is no room with that code.");
            if (text.IndexOf("network", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("connect", StringComparison.OrdinalIgnoreCase) >= 0)
                return MechText.T("Could not reach the online service. Check the connection.");
            return MechText.T("Online play is not available right now.");
        }

        void StartHosting(MechLoadoutChoice loadout)
        {
            _leaving = false;
            _network.ConnectionApprovalCallback = Approve;
            Subscribe();
            if (!_network.StartHost())
            {
                Fail(MechText.T("Could not open the room."));
                return;
            }

            ListenToAll();
            // The room starts as the teams page was left: the same bots, map and length.
            Room = MechRoom.From(MechSession.LoadSavedTeams() ?? new MechTeams(), CleanName(PilotName), loadout, LocalId);
            Seat(LocalId, PilotName, loadout);
            Say(string.Empty);
            SendRoom();
        }

        void StartJoining(MechLoadoutChoice loadout)
        {
            _leaving = false;
            _pendingLoadout = loadout;
            Subscribe();
            if (!_network.StartClient())
            {
                Fail(MechText.T("Could not reach the room."));
                return;
            }

            ListenToAll();
            Say(MechText.T("Joining the room..."));
        }

        MechLoadoutChoice _pendingLoadout;

        void Subscribe()
        {
            _network.OnClientConnectedCallback -= OnConnected;
            _network.OnClientDisconnectCallback -= OnDisconnected;
            _network.OnTransportFailure -= OnTransportFailure;
            _network.OnClientStopped -= OnStopped;
            _network.OnClientConnectedCallback += OnConnected;
            _network.OnClientStopped += OnStopped;
            _network.OnClientDisconnectCallback += OnDisconnected;
            _network.OnTransportFailure += OnTransportFailure;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void ListenToAll()
        {
            CustomMessagingManager messages = _network.CustomMessagingManager;
            messages.RegisterNamedMessageHandler(RoomMessage, OnRoomMessage);
            messages.RegisterNamedMessageHandler(HelloMessage, OnHello);
            messages.RegisterNamedMessageHandler(SeatMessage, OnSeatMessage);
            messages.RegisterNamedMessageHandler(LoadoutMessage, OnLoadoutMessage);
            messages.RegisterNamedMessageHandler(SlipMessage, OnSlipMessage);
            messages.RegisterNamedMessageHandler(SideMessage, OnSideMessage);
            foreach (KeyValuePair<string, Action<ulong, FastBufferReader>> handler in _handlers)
                messages.RegisterNamedMessageHandler(handler.Key, (sender, reader) => handler.Value(sender, reader));
        }

        /// <summary>Hears a message of the battle. Only the latest listener for a name is kept.</summary>
        internal void Listen(string name, Action<ulong, FastBufferReader> handler)
        {
            _handlers[name] = handler;
            if (_network != null && _network.CustomMessagingManager != null)
                _network.CustomMessagingManager.RegisterNamedMessageHandler(name, (sender, reader) => handler(sender, reader));
        }

        internal void StopListening(string name)
        {
            _handlers.Remove(name);
            if (_network != null && _network.CustomMessagingManager != null)
                _network.CustomMessagingManager.UnregisterNamedMessageHandler(name);
        }

        /// <summary>The host turns away games of another version, and anybody once the room is full or fighting.</summary>
        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            response.CreatePlayerObject = false;
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                response.Approved = true;
                return;
            }

            string version = request.Payload != null ? Encoding.UTF8.GetString(request.Payload) : string.Empty;
            if (version != Protocol)
            {
                response.Approved = false;
                response.Reason = "version";
            }
            else if (Room == null || Room.inBattle || Room.drawing)
            {
                response.Approved = false;
                response.Reason = "battle";
            }
            else if (Room.FreeSeat() < 0)
            {
                response.Approved = false;
                response.Reason = "full";
            }
            else
            {
                response.Approved = true;
            }
        }

        void OnConnected(ulong client)
        {
            if (_network.IsHost || client != _network.LocalClientId) return;
            // In: say who this pilot is, and the host gives them a seat.
            SendToHost(HelloMessage, writer =>
            {
                writer.WriteValueSafe(PilotName);
                writer.WriteValueSafe(JsonUtility.ToJson(_pendingLoadout ?? new MechLoadoutChoice()));
            });
        }

        void OnDisconnected(ulong client)
        {
            if (_network.IsHost)
            {
                if (client == NetworkManager.ServerClientId || Room == null) return;
                Room.Remove((long)client);
                SendRoom();
                // A pilot who leaves while the others draw their slips no longer holds up the launch.
                LaunchWhenReady();
                return;
            }

            // Only this game's own connection matters here: the host is gone, or never let it in.
            Debug.Log($"Online: disconnected {client}, local {_network.LocalClientId}, reason '{_network.DisconnectReason}'");
            if (client != _network.LocalClientId && client != NetworkManager.ServerClientId) return;
            if (_leaving) return;
            string reason = _network.DisconnectReason;
            string message = reason == "closed" ? MechText.T("The host closed the room.")
                : reason == "version" ? MechText.T("The room runs another version of the game.")
                : reason == "battle" ? MechText.T("That room is in a fight. Try again when it is back in the lobby.")
                : reason == "full" ? MechText.T("That room is full.")
                : Room == null ? MechText.T("Could not reach the room.")
                : MechText.T("The host closed the room.");
            Leave(message);
        }

        /// <summary>This game's side of the connection stopped, whatever the reason.</summary>
        void OnStopped(bool wasHost)
        {
            if (_leaving || wasHost) return;
            Leave(Room == null ? MechText.T("Could not reach the room.") : MechText.T("The host closed the room."));
        }

        void OnTransportFailure()
        {
            if (!_leaving) Leave(MechText.T("Lost the connection to the room."));
        }

        void Fail(string message)
        {
            Debug.LogWarning($"Online: {message}");
            LastMessage = message;
            Status = string.Empty;
            if (_network != null && (_network.IsListening || _network.ShutdownInProgress)) _network.Shutdown();
            Room = null;
            JoinCode = string.Empty;
            Changed?.Invoke();
        }

        /// <summary>
        /// Leaves the room. A host closes it for everybody. Back on the online page, which shows the message
        /// when there is one.
        /// </summary>
        public static void Leave(string message = null, bool goToLobby = true)
        {
            MechNet net = Instance;
            if (net == null || net._leaving) return;
            Debug.Log($"Online: left the room. {message}");
            net._leaving = true;
            LastMessage = message;
            bool wasFighting = MechNetBattle.Current != null;
            net.Room = null;
            net.JoinCode = string.Empty;
            net.Status = string.Empty;
            net._loadedBattle = -1;
            Damageable.Decide = null;
            Instance = null;
            s_Closing = net;
            Changed?.Invoke();
            net.StartCoroutine(net.Close());
            if (goToLobby && (wasFighting || SceneManager.GetActiveScene().name != MechSession.LobbyScene)) ToLobby();
        }

        /// <summary>
        /// Shuts the connection. A host first tells everybody the room is closing, and gives that a moment to
        /// go out, so nobody waits for their connection to time out.
        /// </summary>
        System.Collections.IEnumerator Close()
        {
            if (_network != null && _network.IsHost)
            {
                foreach (ulong client in new List<ulong>(_network.ConnectedClientsIds))
                    if (client != NetworkManager.ServerClientId) _network.DisconnectClient(client, "closed");
                yield return new WaitForSecondsRealtime(0.3f);
            }

            ShutNow();
        }

        void ShutNow()
        {
            if (s_Closing == this) s_Closing = null;
            if (_network != null && _network.IsListening) _network.Shutdown(true);
            DestroyImmediate(gameObject);
        }

        static void ToLobby()
        {
            if (!MechSession.CanLoadScene(MechSession.LobbyScene)) return;
            MechSession.StartOnline = true;
            MechSession.LoadScene(MechSession.LobbyScene);
        }

        // ---- The room ----

        void Seat(long client, string name, MechLoadoutChoice loadout)
        {
            int seat = Room.SeatOf(client);
            if (seat < 0) seat = Room.FreeSeat();
            if (seat < 0) return;
            Room.seats[seat] = new MechRoomSeat
            {
                bot = Room.seats[seat].bot,
                taken = true,
                client = client,
                name = string.IsNullOrEmpty(CleanName(name)) ? "PILOT" : CleanName(name),
                loadout = Valid(loadout) ? loadout : new MechLoadoutChoice(),
            };
        }

        static bool Valid(MechLoadoutChoice loadout) =>
            loadout != null && loadout.weapons != null && loadout.weapons.Length == MechWeapons.SlotCount;

        void OnHello(ulong sender, FastBufferReader reader)
        {
            if (!_network.IsHost || Room == null) return;
            reader.ReadValueSafe(out string name);
            reader.ReadValueSafe(out string json);
            if (Room.inBattle || Room.drawing || (Room.SeatOf((long)sender) < 0 && Room.FreeSeat() < 0))
            {
                _network.DisconnectClient(sender, Room.inBattle || Room.drawing ? "battle" : "full");
                return;
            }

            Seat((long)sender, name, ReadLoadout(json));
            SendRoom();
        }

        static MechLoadoutChoice ReadLoadout(string json)
        {
            try
            {
                return JsonUtility.FromJson<MechLoadoutChoice>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        void OnSeatMessage(ulong sender, FastBufferReader reader)
        {
            if (!_network.IsHost || Room == null || Room.inBattle || Room.drawing) return;
            reader.ReadValueSafe(out int seat);
            if (Room.Move((long)sender, seat)) SendRoom();
        }

        void OnLoadoutMessage(ulong sender, FastBufferReader reader)
        {
            if (!_network.IsHost || Room == null) return;
            reader.ReadValueSafe(out string json);
            SetLoadout((long)sender, ReadLoadout(json));
        }

        void SetLoadout(long client, MechLoadoutChoice loadout)
        {
            int seat = Room.SeatOf(client);
            if (seat < 0 || !Valid(loadout) || Room.inBattle || Room.drawing) return;
            Room.seats[seat].loadout = loadout;
            SendRoom();
        }

        void OnRoomMessage(ulong sender, FastBufferReader reader)
        {
            if (_network.IsHost || sender != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out string json);
            MechRoom room;
            try
            {
                room = JsonUtility.FromJson<MechRoom>(json);
            }
            catch (ArgumentException)
            {
                return;
            }

            if (room == null || !room.IsValid) return;
            bool first = Room == null;
            Room = room;
            if (first) Status = string.Empty;
            Changed?.Invoke();
            FollowRoom();
        }

        /// <summary>The host's game sends the room to everybody else, and follows it itself.</summary>
        void SendRoom()
        {
            if (!_network.IsHost || Room == null) return;
            string json = JsonUtility.ToJson(Room);
            SendToClients(RoomMessage, writer => writer.WriteValueSafe(json), NetworkDelivery.ReliableFragmentedSequenced);
            Changed?.Invoke();
            FollowRoom();
        }

        /// <summary>Into the fight when the room starts one, back to the lobby when it ends.</summary>
        void FollowRoom()
        {
            if (Room.inBattle && Room.battle != _loadedBattle)
            {
                int seat = MySeat;
                if (seat < 0) return;
                _loadedBattle = Room.battle;
                MechSession.Choice = Room.seats[seat].loadout.Clone();
                MechSession.Fortune = Room.seats[seat].fortune;
                MechSession.Teams = null;
                string scene = MechMaps.Find(Room.map).scene;
                if (MechSession.CanLoadScene(scene)) MechSession.LoadScene(scene);
            }
            else if (!Room.inBattle && _loadedBattle >= 0)
            {
                _loadedBattle = -1;
                ToLobby();
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Room == null || !Room.inBattle) return;
            MechMatch match = FindAnyObjectByType<MechMatch>();
            if (match == null) return;
            match.gameObject.AddComponent<MechNetBattle>().Begin(this, Room.Clone(), MySeat);
        }

        // ---- What pilots ask of the room ----

        /// <summary>Moves this pilot to another seat, when it is open and free.</summary>
        public void RequestSeat(int seat)
        {
            if (Room == null || Room.inBattle || Room.drawing) return;
            if (_network.IsHost)
            {
                if (Room.Move(LocalId, seat)) SendRoom();
                return;
            }

            SendToHost(SeatMessage, writer => writer.WriteValueSafe(seat));
        }

        /// <summary>Tells the room about the mech this pilot built.</summary>
        public void SendLoadout(MechLoadoutChoice loadout)
        {
            if (Room == null || !Valid(loadout)) return;
            if (_network.IsHost)
            {
                SetLoadout(LocalId, loadout.Clone());
                return;
            }

            string json = JsonUtility.ToJson(loadout);
            SendToHost(LoadoutMessage, writer => writer.WriteValueSafe(json));
        }

        /// <summary>Moves this pilot to a free seat on the other team.</summary>
        public void SwitchSides()
        {
            if (Room == null || Room.inBattle || Room.drawing) return;
            if (_network.IsHost)
            {
                if (Room.SwitchSides(LocalId)) SendRoom();
                return;
            }

            SendToHost(SideMessage, writer => writer.WriteValueSafe(true));
        }

        void OnSideMessage(ulong sender, FastBufferReader reader)
        {
            if (!_network.IsHost || Room == null || Room.inBattle || Room.drawing) return;
            if (Room.SwitchSides((long)sender)) SendRoom();
        }

        /// <summary>
        /// Tells the room the slip this pilot drew: as soon as the drawing starts, so it holds even if the
        /// launch comes first, and again with <paramref name="ready"/> once they are done looking at it.
        /// </summary>
        public void SendSlip(Fortune fortune, bool ready)
        {
            if (Room == null || !Room.drawing) return;
            if (_network.IsHost)
            {
                TakeSlip(LocalId, fortune, ready);
                return;
            }

            SendToHost(SlipMessage, writer =>
            {
                writer.WriteValueSafe((byte)fortune);
                writer.WriteValueSafe(ready);
            });
        }

        void OnSlipMessage(ulong sender, FastBufferReader reader)
        {
            if (!_network.IsHost || Room == null) return;
            reader.ReadValueSafe(out byte fortune);
            reader.ReadValueSafe(out bool ready);
            if (fortune > (byte)Fortune.Lower) return;
            TakeSlip((long)sender, (Fortune)fortune, ready);
        }

        void TakeSlip(long client, Fortune fortune, bool ready)
        {
            int seat = Room.SeatOf(client);
            if (seat < 0 || !Room.drawing) return;
            MechRoomSeat pilot = Room.seats[seat];
            // A slip, once drawn, stands.
            if (pilot.fortune == Fortune.None) pilot.fortune = fortune;
            pilot.ready |= ready;
            SendRoom();
            LaunchWhenReady();
        }

        // ---- What only the host decides ----

        /// <summary>Puts a bot in a seat nobody sits in, or takes it out.</summary>
        public void ToggleBot(int seat)
        {
            if (IsHostIdle() && Room.ToggleBot(seat)) SendRoom();
        }

        public void SetMap(string id)
        {
            if (IsHostIdle() && Room.SetMap(id)) SendRoom();
        }

        public void SetLength(string id)
        {
            if (!IsHostIdle()) return;
            Room.length = MechMatchLengths.Find(id).id;
            SendRoom();
        }

        bool IsHostIdle() => _network != null && _network.IsHost && Room != null && !Room.inBattle && !Room.drawing;

        /// <summary>The fight can start: both teams have somebody in them.</summary>
        public bool CanLaunch => Room != null && !Room.inBattle && !Room.drawing && Room.Strength(0) > 0 &&
                                 Room.Strength(1) > 0;

        /// <summary>Seconds the pilots have to draw their slips before the fight starts without them.</summary>
        public const float DrawSeconds = 25f;

        float _drawEndsAt;

        /// <summary>
        /// Starts the fight for everybody in the room. First every pilot is asked, as on the way into any
        /// fight, whether to draw a fortune slip; the fight starts once they all have answered.
        /// </summary>
        public void Launch()
        {
            if (!IsHostIdle() || !CanLaunch) return;
            Room.ClearSlips();
            Room.drawing = true;
            _drawEndsAt = Time.unscaledTime + DrawSeconds;
            SendRoom();
        }

        /// <summary>The host takes the launch back while the slips are being drawn.</summary>
        public void CancelLaunch()
        {
            if (_network == null || !_network.IsHost || Room == null || !Room.drawing) return;
            Room.ClearSlips();
            SendRoom();
        }

        void Update()
        {
            if (IsHostGame && Room != null && Room.drawing && Time.unscaledTime >= _drawEndsAt) StartFight();
        }

        void LaunchWhenReady()
        {
            if (Room != null && Room.drawing && Room.AllReady) StartFight();
        }

        void StartFight()
        {
            if (!IsHostGame || Room == null || !Room.drawing) return;
            Room.drawing = false;
            foreach (MechRoomSeat seat in Room.seats) seat.ready = false;
            if (Room.Strength(0) == 0 || Room.Strength(1) == 0)
            {
                // Somebody left while the slips were drawn, and a team has nobody in it now.
                Room.ClearSlips();
                SendRoom();
                return;
            }

            Room.inBattle = true;
            Room.battle++;
            Room.seed = NewSeed();
            SendRoom();
        }

        static int NewSeed() => Mathf.Max(1, Environment.TickCount & int.MaxValue);

        /// <summary>The same fight again, for everybody, with the same slips.</summary>
        public void Rematch()
        {
            if (_network == null || !_network.IsHost || Room == null || !Room.inBattle) return;
            Room.battle++;
            Room.seed = NewSeed();
            SendRoom();
        }

        /// <summary>Ends the fight and takes everybody back to the room.</summary>
        public void ReturnToRoom()
        {
            if (_network == null || !_network.IsHost || Room == null || !Room.inBattle) return;
            Room.inBattle = false;
            Room.ClearSlips();
            SendRoom();
        }

        // ---- Sending ----

        internal bool IsHostGame => _network != null && _network.IsHost;

        internal void SendToHost(string name, Action<FastBufferWriter> write,
            NetworkDelivery delivery = NetworkDelivery.ReliableSequenced)
        {
            if (_network == null || !_network.IsConnectedClient && !_network.IsHost) return;
            var writer = new FastBufferWriter(256, Allocator.Temp, 64 * 1024);
            try
            {
                write(writer);
                _network.CustomMessagingManager.SendNamedMessage(name, NetworkManager.ServerClientId, writer, delivery);
            }
            finally
            {
                writer.Dispose();
            }
        }

        readonly List<ulong> _targets = new List<ulong>();

        /// <summary>Sends from the host to every other game, but one when asked.</summary>
        internal void SendToClients(string name, Action<FastBufferWriter> write,
            NetworkDelivery delivery = NetworkDelivery.ReliableSequenced, ulong except = ulong.MaxValue)
        {
            if (_network == null || !_network.IsHost) return;
            _targets.Clear();
            foreach (ulong client in _network.ConnectedClientsIds)
                if (client != NetworkManager.ServerClientId && client != except) _targets.Add(client);
            if (_targets.Count == 0) return;
            var writer = new FastBufferWriter(256, Allocator.Temp, 64 * 1024);
            try
            {
                write(writer);
                _network.CustomMessagingManager.SendNamedMessage(name, _targets, writer, delivery);
            }
            finally
            {
                writer.Dispose();
            }
        }
    }
}
