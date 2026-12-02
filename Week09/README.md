# Week 9 — Homework 5: our star, on Epic's road

**Team Takla:** Yusuf Arda Göçer · Efe Can Eser · Bora Deniz Nural — Unity 6000.3.2f1 · FishNet 4.7.4 · branch `dgd0005-EfeCanEser`

Our Pong stays a star: one host in the middle, the guests around it. Only the road between the PCs changes, from Tugboat / Unity Relay to FishyEOS (Epic Online Services).

## Before we start

- [x] Our newest Pong works: Start Host, a guest joins (Week 6, Homework 3).
- [x] All work is on the branch `dgd0005-EfeCanEser`.

## Step 1 — a product at Epic

- [x] `.gitignore` (in `Pong/`, and the repo root one for safety): `Assets/StreamingAssets/EOS/`. Committed before any key existed.
- [x] Developer Portal, organization TAKLA: product **Pong-EfeCanEser**.
- [x] Product Settings ▸ Clients: client policy **Peer2Peer** (type Peer2Peer), client **PongClient** with that policy.
- [x] Five values ready: Product ID, Sandbox ID (Live), Deployment ID (Live Deployment), Client ID, Client Secret.

No credit card was asked for. The portal asked once to accept the EOS Standard Services agreement for the organization.

## Step 2 — two packages, five keys

- [x] `com.playeveryware.eos` (EOS Plugin for Unity 6.3.0, EOS SDK 1.20) from `https://github.com/EOS-Contrib/eos_plugin_for_unity_upm.git`
- [x] `com.etdofresh.fishyeos` (FishyEOS 0.0.6) from `https://github.com/ETdoFresh/FishyEOS.git?path=/FishNet/Plugins/FishyEOS`
- [x] EOS Plugin ▸ EOS Configuration: the five values, Product Version `1.0`, Windows ▸ Deployment = Live Deployment, Client Credentials = PongClient, Save All Changes.
- [x] `git status`: nothing under `Assets/StreamingAssets/EOS/` (`git check-ignore` confirms the rule).
- [x] No EOSManager in the scene. FishyEOS makes one at runtime (`DontDestroyOnLoad`).

One fix we needed: the newest FishyEOS does not compile against the newest EOS SDK (`AuthDataLogin.cs(28,42): error CS0117: 'LoginCredentialType' does not contain a definition for 'Password'`, the SDK removed that login type). We embedded the package (`Pong/Packages/com.etdofresh.fishyeos/`) and deleted that one `case` line. Our login type is Device ID, so nothing we use changed, and a partner who clones the repo gets the fixed copy.

## Step 3 — change the road

- [x] NetworkManager ▸ Add Component ▸ FishyEOS. TransportManager ▸ Transport = FishyEOS.
- [x] Socket Name `FishyEOS`, Remote Server Product User Id empty, Auto Authenticate on (login type Device ID).
- [x] Tugboat and UnityTransport stay on the object, unused.

Play ▸ the old **Start Host**, Console:

```
Local server is starting for FishyEOS. Listening on port 0.
[Server] Starting
LogEOSConnect(Error): DeviceId access credentials not found on the local device.   <- first run only, FishyEOS then creates one
[ServerPeer] Authenticated with EOS Connect. 0002c20e9c614577a60a563ed66b723d
[ServerPeer] Started listening for incoming connections.
[Server] Started
[Client] Started
[Host] This process is the server AND a client. RTT is 0 ms.
[Server] Spawned paddle #3 for client 32767: LEFT. All.Count = 1
```

The host's own client is client 32767 now (FishyEOS gives the host client `short.MaxValue`), not 0 as on Tugboat. Our scripts never assumed a number, so nothing broke.

1. **Which scripts did we change?** None: only the NetworkManager object in the scene changed, the paddle, ball, score and HUD scripts were not touched.
2. **Why is Start Host slower?** In those two seconds FishyEOS logs this PC in to EOS Connect with its Device ID (and creates the Device ID the first time), gets back the Product User ID that is our address, and opens the P2P socket; the server is `Started` only after that.

## Step 4 — two buttons and an id

In `ConnectionHud` (Notes 5.2):

- [x] Fields `_myId` and `_hostId`, methods `HostP2P` and `JoinP2P`.
- [x] `OnServerState`: on `Started`, `_myId = _nm.TransportManager.GetTransport<FishyEOS>().LocalProductUserId;`. On `Stopped` it goes back to `""`.
- [x] `OnGUI`, nothing running: **Host P2P**, a text field for `_hostId`, **Join P2P**.
- [x] Server `Started`: `MY ID:` and the id under it (its own line, so 32 characters are never cut by the 300 px box), and **Copy** → `GUIUtility.systemCopyBuffer = _myId;`.
- [x] Stop Host: `_myId = "";`.

Play ▸ **Host P2P**: after about two seconds the HUD shows `MY ID: 0002c20e9c614577a60a563ed66b723d`, 32 characters. **Copy**, then pasted into a text file: `0002c20e9c614577a60a563ed66b723d`, the same id, and the same one the Console printed in `[ServerPeer] Authenticated with EOS Connect.` Stop Host: back to the buttons, the id is gone.

![Host P2P: the id on the HUD](img/step4_host_id.png)

## Step 5 — the partner joins

Two players meet only with the same keys, so the partner runs our Pong with our keys.

- [x] The partner gets branch `dgd0005-EfeCanEser` (clone) or our Windows build `Pong_Week09_P2P.zip`, plus the folder `Assets/StreamingAssets/EOS/` as a zip, in a private message. Not on GitHub, not in the group chat.
- [x] Host: Efe's PC, **Host P2P**, id `0002c20e9c614577a60a563ed66b723d` sent by private message.
- [ ] Partner (Yusuf or Bora): paste the id, **Join P2P**, play to 3 points, then Efe clicks **Stop Host** in the middle of a rally.

One thing we found while making the build: the EOS plugin crashes on its first log line when the game folder has Turkish letters in its path (`ExecutionEngineException: String conversion error: Illegal byte sequence`, our first build sat in a folder named with `ç`, `ı` and `ş`). Host P2P then does nothing. Moved to `D:\PongKit\`, it works. The partner's instructions say: unzip to a path without Turkish letters.

| What we do | Host PC (Efe) | Partner PC |
|---|---|---|
| Host P2P, partner joins | LEFT paddle, RTT 0 on the host side (the HUD reads 33 ms, one tick, the same as Week 5) | RIGHT paddle, RTT: from the partner's HUD |
| Play | one ball, one score | the same ball, the same score |
| Stop Host | back to the buttons (tested) | `HOST LEFT` |

1. **What did the guest type instead of an IP?** The host's Product User ID, the 32 characters `0002c20e9c614577a60a563ed66b723d`, pasted, not typed.
2. **The host stopped and the guest's game ended: star or mesh?** A star: the guest was connected only to the host, so when the middle of the star leaves there is nobody left to talk to; in a mesh the other players would still be connected to each other.
3. **A third player joins as a spectator: how many connections?** Our star has 2 (each guest to the host, n − 1); a mesh of 3 would have 3 × 2 ÷ 2 = 3, and the gap grows fast (4 players: 3 against 6).

## Step 6 — direct or relayed?

- [x] `WatchConnections` and `OnPeer` (Notes 6) in `ConnectionHud`. `WatchConnections();` runs in `OnServerState` on `Started`, next to `_myId`. On `Stopped` the notification is removed again, so a second Host P2P does not print every line twice.
- [x] HUD toggle **Force relay**. `HostP2P` and `JoinP2P` start with `ApplyRelayControl()`: the two `SetRelayControl` lines, `ForceRelays` when the toggle is on, `AllowRelays` when it is off (so turning it off really goes back to the default without a restart).
- [x] Tested on the host: toggle off ▸ `[P2P] Relay control: AllowRelays`, toggle on ▸ `[P2P] Relay control: ForceRelays`, then `A new connection established listener has been bound` from EOS.

| Setting | Host Console says | Guest RTT |
|---|---|---|
| `AllowRelays` (default) | `[P2P] <guest id>: DirectConnection` or `RelayedConnection`, from the run with the partner | from the partner's HUD |
| `ForceRelays` | `[P2P] <guest id>: RelayedConnection` | from the partner's HUD |

1. **Which road is faster, and why?** The direct one: the bytes go PC to PC in one leg, while the relay adds a second leg through Epic's server (and that server can be in another country).
2. **What does a direct line tell your partner about you?** Our public IP address (and so roughly where we live and which provider we use); with the relay they only see Epic's server.
3. **A game for strangers: which setting?** `ForceRelays`: a stranger never gets our IP, and we pay for it with a slower RTT.
