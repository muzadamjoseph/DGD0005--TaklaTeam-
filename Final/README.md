# Gato: Fish Grab (DGD0005 Final Project)

Team: TaklaTeam. Efe Can Eser, Yusuf Arda Göçer, Bora Deniz Nural

Our game is based on **The Journey of Gato**, a single-player 2D platformer about a samurai cat that we made
earlier. For this project we turned it into a small multiplayer game:

* up to **3 cats** (Gato, Miso, Pamuk) in one arena, everything fits on one screen
* the server puts a holographic **fish** somewhere in the arena, the first cat that touches it gets **+1**
* **E** throws a shuriken (once every 2 s). If it hits another cat, that cat flashes white, is stunned for 1.2 s
  and **drops one fish**. Then it is safe for 1.5 s, so one player can not keep another one stunned
* the first cat with **5 fish wins** the round. After 5 seconds a new round starts

The game is the same in both folders. Only the network is different:

| folder | architecture | who is the server |
|---|---|---|
| [`dedicated/`](dedicated) | dedicated server (Part A) | a separate server program. Nobody plays on it |
| [`listen/`](listen) | listen server (Part B) | the player who presses **HOST GAME** |

The only code difference between the two folders is one line in `Assets/Scripts/Net/NetMode.cs`
(`Listen = false` / `Listen = true`).

## Versions

* **Unity 6000.3.2f1** (same as the course)
* **FishNet 4.7.4** (in `Assets/FishNet`, same as the course)
* FishyUnityTransport (UTP for FishNet), git package, commit `08756d9`
* Unity Multiplayer Services 2.5.0 (only used for the Relay join code in the listen version)

## Opening the project

1. Install Unity **6000.3.2f1** with **Windows Build Support** in Unity Hub.
2. Unity Hub > Add > Add project from disk > choose `Final/dedicated` (or `Final/listen`).
3. The first time Unity downloads the packages, so this takes a few minutes. Git must be installed, because
   FishyUnityTransport comes from GitHub.
4. Open the scene `Assets/Game/Arena.unity`. This is the only scene of the game.

## Making the Windows build

In both folders: **File > Build Profiles > Windows > Build**, and choose an empty folder (for example `Builds/`).
You get `GatoFishGrab.exe`. The same exe works as the server and as a player (see below).

Copy the build folder to every computer that plays. The second computer does not need Unity.

## Part A: starting the dedicated server version (`dedicated/`)

You need: 1 computer for the server (it can be one of the players' computers too), 2 computers for players,
all on the same network (same Wi-Fi or same LAN).

**1. Start the server program** on the server computer. Open a terminal in the build folder and run:

```
GatoFishGrab.exe -batchmode -nographics -server -logFile server_log.txt
```

* No window opens. This is the server. It only runs the game, nobody plays on it.
* `-port 7771` changes the port. The default port is **7770 (UDP)**.
* The log file shows what the server decides, for example `[Match] Gato grabbed a fish: 3/5` or
  `[Server] Miso (client 2): REFUSED: blink ...`.
* The first time, Windows Firewall asks if `GatoFishGrab.exe` can use the network. Click **Allow**. If the
  network is set to *Public*, also tick Public (or set the Wi-Fi to *Private* in Windows settings).
* To stop the server, close the terminal or press Ctrl+C.

**2. Find the server's IP address:** on the server computer run `ipconfig` and look for the *IPv4 Address*
of the Wi-Fi or Ethernet adapter, for example `192.168.1.3`.

**3. Start the game on each player's computer** (double-click `GatoFishGrab.exe`). In the box in the middle:
type the server IP into *Server IP*, keep port `7770`, press **JOIN SERVER**.

Each player gets a cat. A third player can join the same way. A fourth player only watches.

**We live in different places, so we used Tailscale.** Tailscale is a free program that puts our computers in
one private network over the internet, as if they were on the same Wi-Fi. Every computer gets an address like
`100.x.x.x` (the game's start box shows it as *(Tailscale)*). Everything above stays the same: you only type the
server's `100.x.x.x` address instead of `192.168.x.x`. Windows often treats the Tailscale network as *Public*,
so the firewall rule must also allow Public networks (our `Firewall_Allow.bat` adds a rule for UDP 7770).

## Part B: starting the listen server version (`listen/`)

You need 2 computers (3 if you want 3 cats). There is no server program in this version.

**With an IP address (same network):**

1. Player 1 (the host) starts the game and presses **HOST GAME**. This window is now the server **and** a
   player. The top bar shows the host's IP address and the port.
2. Player 2 (the guest) starts the game on another computer, types the host's IP into *Host IP*, keeps port
   `7770` and presses **JOIN HOST**.
3. Windows Firewall on the **host** computer must allow `GatoFishGrab.exe` (see Part A).

**With a Unity Relay join code (bonus, works across different networks, no IP needed):**

1. The host presses **Host via Relay**. After a moment a six-letter **JOIN CODE** appears in the top bar.
2. The guest types the code into the field next to **Join via Relay** and presses it.

The Relay uses our Unity Cloud project (Relay is enabled there). No keys or passwords are in this repository.
Players sign in anonymously.

## Controls

| key | what it does |
|---|---|
| A / D or arrow keys | run |
| Space | jump |
| E | throw a shuriken (every 2 s, the bar shows RECHARGING / READY) |
| F7 | latency test on/off: adds **150 ms** to every packet this computer sends |
| F8 | cheat 1: "I took the fish" while standing far away from it |
| F9 | cheat 2: teleport onto the fish |
| F10 | cheat 3: "+1 fish for me" |
| R | restart the round (only the host can) |
| M | all sound on/off. **MUSIC** and **SFX** have their own slider in the bottom right corner (saved) |

## Who decides what (authority)

| what | who decides | how |
|---|---|---|
| my own running and jumping | my computer, then the **server checks it** | the owner moves its cat at once, so it feels good. Every tick it sends its position. The server refuses a move that is too far for the time that passed, or outside the arena, and puts the cat back |
| where the fish appears | **server** | random spot, not the last one, not under a cat |
| who got the fish | **server** | it checks the distance between the fish and the positions it has accepted. A client cannot say "I took it" |
| shuriken hits | **server** | the server flies its own copy of the shuriken and checks it against the accepted positions. Clients only show a picture |
| stun and dropped fish | **server** | |
| score and winner | **server** | `Fish` on every cat and `Winner` are SyncVars. Only the server writes them |
| new round | **server** (in the listen version: the host, because the host is the server) | |

All of this is in `Assets/Scripts/Net/Match.cs` and `CatPlayer.cs` (look for `[ServerRpc]` and "Server only").

**The cheats we show** (the result is shown in red under the top bar and in the ARENA FEED in the top right corner):

* F8: the server measures the distance to the fish and answers `REFUSED: fish is 12.8 m away`.
* F9: the cheater's own screen moves the cat, but the server sees a jump of many metres in one tick and answers
  `REFUSED: blink (12.8 m in 0.03 s)`. The cat goes back. The other players never see the teleport.
* F10: on a dedicated server client: `REFUSED: server only`.

## Same game on every screen, also for late joiners

Everything that matters is **state** in SyncVars and a SyncList, not one-time messages:
the accepted position of every cat, its fish count, stunned or not, the fish position, the round, the winner
and the last 6 lines of the server feed. A player who joins in the middle of a round gets all of these with the
spawn and sees the same score, fish and cats as the others. Sounds and the shuriken picture are RPCs, because
a late joiner does not need old sounds.

## Latency (RTT and the 150 ms test)

The RTT is in the top left corner (green under 60 ms, yellow, red over 120 ms). FishNet measures it in ticks
(30 ticks/s), so on a LAN it shows 0 or 33 ms. For the test press **F7** on a guest: it adds 150 ms to what
this computer sends, and the RTT goes to about 150-170 ms.

**Who feels it:** the player with the lag feels the delay only on the things the server decides. The fish
disappears a bit later, the score changes later, and a hit lands a bit later. Their own running and jumping
does not wait for the server. The other players see the lagging cat a bit in the past.

**What we did to make it better:**

1. Own movement is predicted locally (the owner moves its cat at once, the server only checks it).
2. The shuriken appears on the thrower's screen at the moment E is pressed. The server still decides the hit.
3. Other cats are smoothed between ticks (interpolation), so they do not jump every 33 ms.
4. The hit circle is a bit bigger than the cat (0.75), because the thrower sees the target a little in the past.
5. The server's move check is not too strict (a small slack), so late packets that arrive together are not
   refused as blinks. A new fish never appears inside that budget around a cat, so F9 is always caught.

## Listen version: what only the host can do, and what happens when the host leaves

* **F10** on the host gives the host +1 fish, and nobody stops it. The host's code runs inside the server, so
  there is nobody to check it. The same key on a guest only sends a request, and the server refuses it.
  The same with **R**: only the host can restart the round.
* The host also has **0 ms** to its own server (RTT 0 to 33 ms). When the host and a guest reach the fish at the
  same moment, the host usually wins.
* **When the host closes the game** (Stop Host or closes the window), the server is gone with it. The guest's
  game shows **HOST LEFT**: "the match is gone for everybody". The guest cannot continue the match. There is
  no host migration.

## Weak points

* **Dedicated:** someone must run (and pay for) a server computer all the time. If the server program stops,
  everybody loses the match (the guest sees *SERVER LOST* after about 5 seconds). The players still need its
  IP and an open port.
* **Listen:** the host is the judge **and** a player. The host can cheat (F10) and has no lag. When the host
  leaves, the match ends for everybody.
* **Both (our own checks):** the server checks speed with a small saved-up budget so that honest players with
  lag are not refused. That means a client can still "jump" up to about 3 m in one step without being caught.
  The server also has no walls of its own: it trusts the client's physics against platforms, and it does not
  stop a stunned cat from walking (a stunned cat still cannot throw or take the fish).

## Files

```
Assets/Scripts/Net/NetMode.cs        dedicated or listen (the only difference)
Assets/Scripts/Net/CatPlayer.cs      one player: input, owner movement, server checks, cheats
Assets/Scripts/Net/Match.cs          the server's decisions: joining, fish, shuriken, score, winner
Assets/Scripts/Net/ShurikenFx.cs     only the flying picture of a shuriken
Assets/Scripts/Tools/ConnectionHud.cs   lobby, top bar, RTT, F7 lag test, Relay buttons
Assets/Scripts/Tools/ServerBootstrap.cs starts the server by itself in -batchmode / -server, stops it when StartServer.bat is closed
Assets/Scripts/Tools/UiSkin.cs          fonts, frames and colours of the on-screen text
Assets/Scripts/Tools/GameAudio.cs       music and effect volume (saved), M mutes
Assets/Scripts/Tools/RelayLink.cs       Unity Relay (listen version)
Assets/Scripts/Editor/ArenaBuilder.cs   builds the Arena scene from the Gato art (menu Gato > Build Arena Scene)
Assets/The Journey of Gato/          art, sounds and scripts of our single-player game (not used by the arena)
```
