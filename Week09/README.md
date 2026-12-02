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
