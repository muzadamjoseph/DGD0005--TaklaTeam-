# Week 9 — Homework 5: our star, on Epic's road

**Team Takla:** Yusuf Arda Göçer · Efe Can Eser · Bora Deniz Nural — Unity 6000.3.2f1 · FishNet 4.7.4 · branch `p2p`

Our Pong stays a star: one host in the middle, the guests around it. Only the road between the PCs changes, from Tugboat / Unity Relay to FishyEOS (Epic Online Services).

## Before we start

- [x] Our newest Pong works: Start Host, a guest joins (Week 6, Homework 3).
- [x] All work is on the branch `p2p`.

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

- [x] The partner gets branch `p2p` (clone) or our Windows build `Pong_Week09_P2P.zip`, plus the folder `Assets/StreamingAssets/EOS/` as a zip, in a private message. Not on GitHub, not in the group chat.
- [x] Host: Efe's PC, **Host P2P**, id `0002c20e9c614577a60a563ed66b723d` sent by private message.
- [x] Yusuf was not needed this week: the homework asks for one host and one partner on a second PC, and Bora and Efe were enough for every step.
- [x] Partner: Bora, on his own PC at his home in another district of the city, ran our build, pasted the id, **Join P2P**, we played to 3 points, then Efe clicked **Stop Host** in the middle of a rally.

One thing we found while making the build: the EOS plugin crashes on its first log line when the game folder has Turkish letters in its path (`ExecutionEngineException: String conversion error: Illegal byte sequence`, our first build sat in a folder named with `ç`, `ı` and `ş`). Host P2P then does nothing. Moved to `D:\PongKit\`, it works. The partner's instructions say: unzip to a path without Turkish letters.

| What we do | Host PC (Efe) | Partner PC (Bora) |
|---|---|---|
| Host P2P, partner joins | LEFT paddle (client 32767), `Server: 2 client(s) on FishyEOS`, RTT 33 ms on the HUD (one tick: the host's own client, the same as Week 5) | RIGHT paddle (client 1), `Client 1 joined as RIGHT`, RTT 120 ms with Force relay (see Step 6) |
| Play | one ball, score `LEFT 1 : 1 RIGHT`, then `1 : 2` | the same ball, the same `1 : 1`, then `1 : 2`, the same feed lines |
| Stop Host | back to the buttons | first run: back to the buttons with no message, our HUD had no `HOST LEFT` yet. After the fix below, run again: **`HOST LEFT`** |

Our window and Bora's window in the same game, both at `LEFT 1 : 1 RIGHT`:

| Host (Efe) | Partner (Bora) |
|---|---|
| ![Efe's window, host](img/step5_host_round1.png) | ![Bora's window, guest](img/step5_partner_round1.jpg) |

Bora's window right after Stop Host, in both rounds: back to the buttons, but nothing told him why.

| Round 1, Force relay off | Round 2, Force relay on |
|---|---|
| ![Bora's window after Stop Host, round 1](img/step5_partner_after_stop.jpg) | ![Bora's window after Stop Host, round 2](img/step6_partner_after_stop_forcerelay.jpg) |

**Fix after the run: `HOST LEFT`.** The guest's client now remembers that it was `Started`. When it reaches `Stopped` and nobody in that window clicked Stop Client, Stop Server or Stop Host, the host went away: the HUD shows a big yellow `HOST LEFT` with "The host stopped, the match is over. Join again with a new id." and the Console prints `[Client] HOST LEFT: the host stopped, the match is over.` It stays until the next Join. A first version compared with the previous state and never fired, because FishNet goes `Started → Stopping → Stopped`, so the state before `Stopped` is `Stopping`. Tested on one PC (a server build plus the editor as a guest, the guest's connection closed from outside the HUD buttons): `HOST LEFT` appears; clicking our own Stop Client does not show it. The partner build was rebuilt with this fix, and Bora ran it once more: Efe clicked **Stop Host**, and Bora's window showed `HOST LEFT`.

![Bora's window after Stop Host, with the fix: HOST LEFT](img/step5_partner_host_left.jpg)

1. **What did the guest type instead of an IP?** The host's Product User ID, the 32 characters `0002c20e9c614577a60a563ed66b723d`, pasted, not typed.
2. **The host stopped and the guest's game ended: star or mesh?** A star: the guest was connected only to the host, so when the middle of the star leaves there is nobody left to talk to; in a mesh the other players would still be connected to each other.
3. **A third player joins as a spectator: how many connections?** Our star has 2 (each guest to the host, n − 1); a mesh of 3 would have 3 × 2 ÷ 2 = 3, and the gap grows fast (4 players: 3 against 6).

## Step 6 — direct or relayed?

- [x] `WatchConnections` and `OnPeer` (Notes 6) in `ConnectionHud`. `WatchConnections();` runs in `OnServerState` on `Started`, next to `_myId`. On `Stopped` the notification is removed again, so a second Host P2P does not print every line twice.
- [x] HUD toggle **Force relay**. `HostP2P` and `JoinP2P` start with `ApplyRelayControl()`: the two `SetRelayControl` lines, `ForceRelays` when the toggle is on, `AllowRelays` when it is off (so turning it off really goes back to the default without a restart).
- [x] Tested on the host: toggle off ▸ `[P2P] Relay control: AllowRelays`, toggle on ▸ `[P2P] Relay control: ForceRelays`, then `A new connection established listener has been bound` from EOS.

Host: Efe, partner: Bora, each at home, in two districts of the same city. Bora's id in our Console: `00026d9b0d5947b691801a5899cd38f1`.

| Setting | Host Console says | Guest RTT |
|---|---|---|
| `AllowRelays` (default) | `[P2P] 00026d9b0d5947b691801a5899cd38f1: RelayedConnection` | the HUD read `0 ms` at `1 : 1`: no usable number, FishNet had not measured a round trip yet when the screenshot was taken |
| `ForceRelays` (both PCs) | `[P2P] 00026d9b0d5947b691801a5899cd38f1: RelayedConnection` | **120 ms** |

Even with `AllowRelays` EOS chose the relay: the punch between our two routers did not get through, so EOS fell back to its TURN relay. The fix list calls that a strict network and a correct result; at least one of our two home connections does not keep one public port for everybody. So both rows went the same road, and 120 ms is what Epic's relay costs us between two homes in the same city (every byte goes to Epic's relay server first and only then to the other PC, two legs instead of one).

Host's Console with the `[P2P]` line, and Bora's HUD at 120 ms, in the Force relay round:

![Efe's editor: RelayedConnection in the Console](img/step6_host_console_forcerelay.webp)

| Host (Efe) | Partner (Bora), RTT 120 ms |
|---|---|
| ![Efe's window, Force relay](img/step6_host_forcerelay.png) | ![Bora's window, Force relay](img/step6_partner_forcerelay.jpg) |

1. **Which road was faster, and why?** We could not race them: both runs ended up on the relay, because our routers did not let the punch through. A direct line would be faster, one leg PC to PC instead of two legs through Epic's server; our 120 ms is the relay's price.
2. **What does a direct line tell your partner about you?** Our public IP address (and so roughly where we live and which provider we use); with the relay they only see Epic's server.
3. **A game for strangers: which setting?** `ForceRelays`: a stranger never gets our IP, and we pay for it with a slower RTT.

AI help: Helped with outlining the roadmap. Other than that, no AI was used.
