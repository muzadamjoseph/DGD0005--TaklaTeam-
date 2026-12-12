# Part C: Gato: Fish Grab, peer-to-peer

In this version there is no server. Gato, Miso and Pamuk each run the whole game and send their moves
directly to the other two (3 connections between 3 computers).

**1. Connect.** One player opens a lobby (Unity Lobby or Epic's lobby) and the others find it there. The
lobby gives each player the others' public address. The problem is the home router: its NAT drops packets
from outside that nobody inside asked for. We would try NAT punch-through first (both sides send at the same
time, so both routers think it is an answer). If that fails, the packets go through a relay, like Epic's relay
in Week 9.

**2. Trust.** Every computer decides about its own cat: its position, its throws, its fish. For things between
cats we need a rule that gives the same answer on every computer. Fish: each peer sends "I touched fish #7 at
tick 1234". The lowest tick wins, and on the same tick the lower player number wins. Hits: the cat that
was hit decides and says "I was hit". The winner is the first cat that all peers agree has 5 fish.

**3. Cheating.** With our dedicated server, F8 ("I took the fish") and F9 (teleport) are refused because the
server checks the distance. Here nobody checks. Also, the victim decides hits, so a cheater can just never
admit a hit and never drop a fish. The others can still notice: every peer runs the same checks and sees
a cat that moves 12 m in one tick or never gets hit. Two honest peers can vote the cheater out. With only two
players it is one word against another.

**4. Latency.** Everybody feels the same delay, because nobody has the 0 ms of our host. For a fast game
with shuriken we would use **rollback**: show your own input at once, and when a late packet says "Miso threw
at tick 1230", go back, apply it and replay. Input delay would make jumping feel heavy.

**5. A player leaves.** The other two continue, because each of them has the whole game. The cat that left
is removed. In our listen version the guest sees *HOST LEFT* and the match is over, so P2P is better here.

**6. The weak point.** Trust. In Fish Grab the score is the whole game, and every player can lie about
their own cat. We accept it only for friends playing together, where nobody needs to pay for a server.

**7. Our choice.** If we sold the game we would use a **dedicated server**. Fish Grab is competitive: one
fish, one score, one winner. Only a server that nobody plays on can decide these fairly and stop F8, F9
and F10. A server for 3 cats is cheap, and the match never ends because one player closed the game.
