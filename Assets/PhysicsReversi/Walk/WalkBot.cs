using System.Collections.Generic;
using UnityEngine;

namespace PhysicsReversi.Walk
{
    // Plays one or both players with nothing but what a person has: a movement direction and the one
    // button (SPEC.md, "Bot"). It fetches a stone, carries it to a cell, stops and puts it down, pausing
    // to "think" between steps so it never acts the instant something changes. It plays only while
    // LocalWalkInput is on, that is while the round runs; LocalWalkInput leaves the players it drives alone.
    [RequireComponent(typeof(LocalWalkInput))]
    public sealed class WalkBot : MonoBehaviour
    {
        [Tooltip("Who plays when no mode was chosen on the title, as when Play starts without the title.")]
        public PlayMode mode = PlayMode.TwoPlayers;
        [Header("Pauses: a random number of seconds between x and y")]
        [Tooltip("Before choosing which stone to fetch next.")]
        public Vector2 thinkSeconds = new Vector2(.5f, 1.2f);
        [Tooltip("Once the stone is in hand, before choosing a cell and setting off.")]
        public Vector2 aimSeconds = new Vector2(.3f, .7f);
        [Tooltip("Standing at the cell, before putting the stone down.")]
        public Vector2 settleSeconds = new Vector2(.25f, .5f);
        [Header("Choices")]
        [Tooltip("How far the stick is pushed: 1 walks as fast as a person can.")]
        [Range(.2f, 1)] public float moveScale = 1;
        [Tooltip("Rating a cell loses per unit of distance from the bot. One captured stone rates 1.")]
        [Min(0)] public float distanceCost = .08f;
        [Tooltip("Up to this much rating is added to each cell at random, so the bot does not always take the best one.")]
        [Min(0)] public float chance = 1.5f;
        [Tooltip("A loose stone of the rival's color within this distance is fetched before the bot's own reserves.")]
        [Min(0)] public float stealRange = 10;
        [Tooltip("A stone the bot has just put down is left alone this long, so it can be confirmed.")]
        [Min(0)] public float regrabSeconds = 4;
        [Header("Handling")]
        [Tooltip("The bot presses the button once the stone is this close.")]
        [Min(.5f)] public float grabDistance = 3;
        [Tooltip("The held stone must be this close to the middle of the cell to be put down.")]
        [Min(.05f)] public float placeTolerance = .5f;
        [Tooltip("A cell counts as taken while a stone lies this close to its middle.")]
        [Min(0)] public float cellClearance = 1.8f;
        [Tooltip("Walking this long without getting anywhere, the bot steps aside.")]
        [Min(.1f)] public float stuckSeconds = .6f;
        [Tooltip("Not reaching the stone in this long, the bot chooses another; not reaching the cell, it puts the stone down where it stands.")]
        [Min(1)] public float giveUpSeconds = 12;
        [Header("Knocking stones out: a throw instead of putting the stone down")]
        [Tooltip("With a stone in hand and a rival's confirmed stone it can aim at, the chance that it throws instead of putting the stone down. Needs Allow Throw on the Carry Authority.")]
        [Range(0, 1)] public float throwChance = .3f;
        [Tooltip("How much of a full charge it lets go at: a random fraction between x and y. Weak throws can fall short.")]
        public Vector2 throwCharge = new Vector2(.8f, 1);
        [Tooltip("Distance from where the stone leaves the hand to the middle of the stone aimed at.")]
        [Min(1)] public float throwDistance = 4.9f;
        [Tooltip("A stone whose middle is this close to the throw's path is in the way, and that line is not used.")]
        [Min(0)] public float laneClearance = 2.7f;
        [Tooltip("Lined up, it throws only if it faces the stone this closely (degrees); otherwise it lines up again.")]
        [Range(.5f, 20)] public float aimDegrees = 4;

        public PlayMode Mode => MatchMode.Chosen ?? mode;
        // Whether the bot plays players[index] of LocalWalkInput. The person plays black (index 0) against it.
        public bool Drives(int index) => Mode == PlayMode.BotDemo || (Mode == PlayMode.VersusBot && index == 1);

        enum Step { Think, Fetch, Lift, Carry, Settle, Place, Line, Charge }
        sealed class Brain
        {
            public Step step;
            public float wait;
            public CarryStone stone;
            public int cell = -1;
            public bool backing;
            // A throw: the rival's stone aimed at, the direction it is thrown in, how much charge, and
            // whether the bot has reached the run-up point behind where it throws from.
            public CarryStone knock;
            public Vector3 throwDirection;
            public float charge;
            public bool lined;
            // Seconds spent on the current stone or cell, and waiting for the held stone to stop swaying.
            public float elapsed, swayWait;
            public Vector3 lastPosition;
            public float stuck, detour;
            public Vector3 detourDirection;
        }
        LocalWalkInput input;
        CarryAuthority authority;
        WalkBoardRecognition board;
        Brain[] brains;
        // When the bot last put each stone down.
        readonly Dictionary<CarryStone, float> placedAt = new Dictionary<CarryStone, float>();

        void Update()
        {
            if (input == null) input = GetComponent<LocalWalkInput>();
            if (input.players == null || input.authority == null) return;
            authority = input.authority;
            if (board == null) board = authority.GetComponent<WalkBoardRecognition>();
            if (board == null || !board.HasSnapshot || board.stones == null) return;
            if (brains == null || brains.Length != input.players.Length) brains = new Brain[input.players.Length];
            bool live = input.isActiveAndEnabled;
            for (int i = 0; i < input.players.Length; i++)
            {
                var player = input.players[i];
                if (brains[i] == null) brains[i] = Fresh();
                if (!Drives(i) || player == null || !player.isActiveAndEnabled) continue;
                // Outside the round LocalWalkInput has stopped everyone; the bot starts afresh next round.
                if (!live) { brains[i] = Fresh(); continue; }
                Tick(brains[i], player);
            }
        }

        Brain Fresh() => new Brain { step = Step.Think, wait = Pause(thinkSeconds) };
        static float Pause(Vector2 range) => Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));

        void Tick(Brain b, WalkPlayer player)
        {
            float dt = Time.deltaTime;
            switch (b.step)
            {
                case Step.Think:
                    Stop(player);
                    if (player.HeldStone != null) { Aim(b); break; }
                    if ((b.wait -= dt) > 0) break;
                    b.stone = PickStone(player);
                    if (b.stone != null) { b.step = Step.Fetch; b.elapsed = b.stuck = 0; b.lastPosition = player.transform.position; }
                    else b.wait = Pause(thinkSeconds);
                    break;

                case Step.Fetch:
                    if (player.HeldStone != null) { Aim(b); break; }
                    if (!Claimable(player, b.stone) || (b.elapsed += dt) > giveUpSeconds) { Rethink(b, player); break; }
                    Vector3 toStone = Flat(b.stone.transform.position - player.transform.position);
                    if (toStone.magnitude <= grabDistance && authority.CanGrab(player, b.stone))
                    {
                        Stop(player);
                        if (authority.TryGrab(player, b.stone)) Aim(b);
                        else Rethink(b, player);
                    }
                    else Walk(b, player, toStone);
                    break;

                case Step.Lift:
                    // In hand: wait for it to arrive, then a moment more, then choose where it goes.
                    Stop(player);
                    if (player.HeldStone == null) { Rethink(b, player); break; }
                    if (player.Arriving || (b.wait -= dt) > 0) break;
                    // Now and then it throws the stone at a rival's confirmed stone instead (SPEC.md, "Bot").
                    if (authority.allowThrow && Random.value < throwChance && PickKnock(player, b))
                    { b.step = Step.Line; b.lined = false; b.elapsed = b.stuck = 0; b.lastPosition = player.transform.position; break; }
                    b.cell = PickCell(player);
                    if (b.cell >= 0) { b.step = Step.Carry; b.backing = false; b.elapsed = b.stuck = 0; b.lastPosition = player.transform.position; }
                    else b.wait = Pause(aimSeconds);
                    break;

                case Step.Carry:
                {
                    if (player.HeldStone == null) { Rethink(b, player); break; }
                    // Someone else got there first: stop and think again.
                    if (!CellFree(b.cell, player)) { Aim(b); break; }
                    // It cannot get there (the path is blocked, or the held stone is caught on
                    // something): it puts the stone down where it stands, as a person would.
                    if ((b.elapsed += dt) > giveUpSeconds) { Stop(player); b.stone = player.HeldStone; if (authority.TryReady(player)) b.step = Step.Place; if (player.HeldStone == null) Placed(b); break; }
                    Vector3 target = board.CellCenter(b.cell, player.transform.position);
                    Vector3 to = Flat(target - player.transform.position);
                    float reach = Flat(player.carryPoint.position - player.transform.position).magnitude;
                    float miss = Flat(player.carryPoint.position - target).magnitude;
                    // Walking toward the cell faces it, so the hand ends over its middle. Too close, or
                    // facing askew, the bot walks off a little and comes in again.
                    if (b.backing)
                    {
                        if (to.magnitude > reach + 1.2f) b.backing = false;
                        else Walk(b, player, -to);
                    }
                    else if (to.magnitude > reach + .1f) Walk(b, player, to);
                    else if (to.magnitude < reach - placeTolerance || miss > placeTolerance) b.backing = true;
                    else { Stop(player); b.step = Step.Settle; b.wait = Pause(settleSeconds); b.swayWait = 0; }
                    break;
                }

                case Step.Settle:
                {
                    Stop(player);
                    if (player.HeldStone == null) { Rethink(b, player); break; }
                    if (!CellFree(b.cell, player)) { Aim(b); break; }
                    if ((b.wait -= dt) > 0) break;
                    Vector3 target = board.CellCenter(b.cell, player.transform.position);
                    // Nudged off the spot meanwhile: walk off and come in again.
                    if (Flat(player.carryPoint.position - target).magnitude > placeTolerance) { b.backing = true; b.step = Step.Carry; break; }
                    // The held stone sways after the walk; it is put down once it hangs over the middle.
                    // If it never does, the bot comes in again.
                    if (Flat(player.HeldStone.Body.position - target).magnitude > placeTolerance)
                    {
                        if ((b.swayWait += dt) > 1) { b.backing = true; b.step = Step.Carry; }
                        break;
                    }
                    // A tap: pressed now, let go next frame, well inside the tap time, so it is put down, not thrown.
                    b.stone = player.HeldStone;
                    if (authority.TryReady(player)) b.step = Step.Place;
                    if (player.HeldStone == null) Placed(b);
                    break;
                }

                case Step.Place:
                    Stop(player);
                    if (player.HeldStone != null) authority.TryRelease(player);
                    Placed(b);
                    break;

                case Step.Line:
                {
                    // Gets behind the stone aimed at: first to a run-up point on the line of the
                    // throw, then a short walk along it.
                    if (player.HeldStone == null) { Rethink(b, player); break; }
                    if (!Knockable(b.knock, player) || (b.elapsed += dt) > giveUpSeconds) { Aim(b); break; }
                    Vector3 here = player.transform.position, aim = b.knock.transform.position;
                    float reach = Flat(player.carryPoint.position - here).magnitude;
                    Vector3 stand = ThrowStand(aim, b.throwDirection, reach);
                    if (!LaneClear(b.knock, stand + b.throwDirection * reach, aim)) { Aim(b); break; }
                    if (!b.lined)
                    {
                        Vector3 runUp = Flat(stand - b.throwDirection * RunUp - here);
                        if (runUp.magnitude > .4f) Walk(b, player, runUp);
                        else b.lined = true;
                        break;
                    }
                    // The last stretch walks straight at the stone, so the bot ends facing it, and
                    // stops where the throw is to leave the hand.
                    Vector3 toAim = Flat(aim - here);
                    if (Flat(stand - here).magnitude > RunUp + 1.5f) { b.lined = false; break; }
                    if (toAim.magnitude > throwDistance + reach) { Walk(b, player, toAim); break; }
                    Stop(player);
                    // Facing askew after a shove or a detour: line up again.
                    if (Vector3.Angle(player.transform.forward, Flat(aim - here)) > aimDegrees) { b.lined = false; break; }
                    b.charge = Pause(throwCharge);
                    if (authority.TryReady(player) && player.IsReady) b.step = Step.Charge;
                    else Aim(b);
                    break;
                }

                case Step.Charge:
                    // Holds the button until the charge it chose, then lets go: a throw.
                    Stop(player);
                    if (player.HeldStone == null) { Rethink(b, player); break; }
                    if (authority.Charge(player) < Mathf.Min(b.charge, 1) && player.IsReady) break;
                    b.stone = player.HeldStone;
                    authority.TryRelease(player);
                    Placed(b);
                    break;
            }
        }

        // A rival's stone confirmed in its cell: what a throw knocks out.
        static bool Knockable(CarryStone stone, WalkPlayer player)
            => stone != null && stone.isActiveAndEnabled && stone.status == StoneStatus.OnBoard && stone.Confirmed
               && !stone.IsFlipping && stone.ownerId == 3 - player.playerId;

        // The run-up: long enough for the bot to turn round and walk straight before it stops to throw.
        const float RunUp = 3;
        // Where the bot stands to throw along direction at a stone lying at aim.
        Vector3 ThrowStand(Vector3 aim, Vector3 direction, float reach) => aim - direction * (throwDistance + reach);

        // A rival's confirmed stone it can throw at, corners first, then edges, then the nearest
        // (BotChoice.KnockRating). Of the eight compass lines and the straight one from the bot, it takes
        // the closest whose path to the stone is clear and whose standing point is on the table.
        bool PickKnock(WalkPlayer player, Brain b)
        {
            Vector3 here = player.transform.position;
            float reach = Flat(player.carryPoint.position - here).magnitude;
            double bestScore = double.NegativeInfinity;
            b.knock = null;
            foreach (var stone in board.stones)
            {
                if (!Knockable(stone, player)) continue;
                double rating = BotChoice.KnockRating(stone.ConfirmedCell);
                if (double.IsNegativeInfinity(rating)) continue;
                Vector3 aim = stone.transform.position;
                float bestWalk = float.PositiveInfinity; Vector3 bestDirection = Vector3.zero;
                for (int k = 0; k <= 8; k++)
                {
                    Vector3 direction = k < 8 ? Quaternion.Euler(0, k * 45, 0) * Vector3.forward : Flat(aim - here).normalized;
                    if (direction.sqrMagnitude < .5f) continue;
                    Vector3 stand = ThrowStand(aim, direction, reach);
                    if (!OnTable(player, stand) || !OnTable(player, stand - direction * RunUp) || !LaneClear(stone, stand + direction * reach, aim)) continue;
                    float walk = Flat(stand - here).magnitude;
                    if (walk < bestWalk) { bestWalk = walk; bestDirection = direction; }
                }
                if (float.IsPositiveInfinity(bestWalk)) continue;
                double score = rating - distanceCost * bestWalk + Random.value * .5f;
                if (score > bestScore) { bestScore = score; b.knock = stone; b.throwDirection = bestDirection; }
            }
            return b.knock != null;
        }

        // No stone but the one aimed at lies near the throw's path from where the stone leaves the hand.
        bool LaneClear(CarryStone aimed, Vector3 from, Vector3 to)
        {
            Vector3 path = Flat(to - from);
            float length = path.magnitude;
            if (length < .01f) return false;
            Vector3 along = path / length;
            foreach (var stone in board.stones)
            {
                if (stone == null || stone == aimed || stone.status == StoneStatus.Held || stone.status == StoneStatus.Removed) continue;
                Vector3 offset = Flat(stone.transform.position - from);
                float t = Mathf.Clamp(Vector3.Dot(offset, along), 0, length);
                if ((offset - along * t).magnitude < laneClearance) return false;
            }
            return true;
        }

        static bool OnTable(WalkPlayer player, Vector3 point)
        {
            var area = player.Tuning.walkableArea;
            if (area == null) return true;
            Bounds bounds = area.bounds; const float margin = 1;
            return point.x > bounds.min.x + margin && point.x < bounds.max.x - margin && point.z > bounds.min.z + margin && point.z < bounds.max.z - margin;
        }

        void Aim(Brain b) { b.step = Step.Lift; b.wait = Pause(aimSeconds); }
        void Rethink(Brain b, WalkPlayer player) { Stop(player); b.step = Step.Think; b.wait = Pause(thinkSeconds); b.stone = null; }
        void Placed(Brain b)
        {
            if (b.stone != null) placedAt[b.stone] = Time.time;
            b.step = Step.Think; b.wait = Pause(thinkSeconds); b.stone = null; b.cell = -1;
        }

        void Stop(WalkPlayer player) => player.SetMovement(Vector3.zero);
        // Walks along direction; when that gets nowhere for a while (a stone too heavy to shove, the
        // table's edge), it steps aside for a moment and tries again.
        void Walk(Brain b, WalkPlayer player, Vector3 direction)
        {
            float dt = Time.deltaTime;
            Vector3 here = player.transform.position;
            float moved = Flat(here - b.lastPosition).magnitude;
            b.lastPosition = here;
            if (b.detour > 0) { b.detour -= dt; player.SetMovement(b.detourDirection * moveScale); return; }
            float expected = player.Tuning.moveSpeed * moveScale * dt;
            b.stuck = moved < expected * .3f ? b.stuck + dt : 0;
            if (b.stuck > stuckSeconds)
            {
                b.stuck = 0; b.detour = .5f;
                b.detourDirection = Quaternion.Euler(0, Random.value < .5f ? 90 : -90, 0) * direction.normalized;
            }
            player.SetMovement(direction.sqrMagnitude > 1e-6f ? direction.normalized * moveScale : Vector3.zero);
        }

        bool Claimable(WalkPlayer player, CarryStone stone)
            => stone != null && stone.CanClaim(player, authority.allowPlacedStonePickup, authority.allowOpponentStonePickup, authority.lockConfirmedStones);

        // The nearest stone it may take, with a loose stone of the rival's color nearby fetched first.
        // Its own stones on the board are left alone for a while after it put them down.
        CarryStone PickStone(WalkPlayer player)
        {
            CarryStone best = null; float bestCost = float.PositiveInfinity;
            Vector3 here = player.transform.position;
            foreach (var stone in board.stones)
            {
                if (!Claimable(player, stone) || stone.Body.linearVelocity.sqrMagnitude > 4) continue;
                float distance = Flat(stone.transform.position - here).magnitude, cost = distance;
                if (stone.status == StoneStatus.OnBoard)
                {
                    if (stone.ownerId == player.playerId)
                    {
                        if (placedAt.TryGetValue(stone, out float at) && Time.time - at < regrabSeconds) continue;
                        cost -= 2;
                    }
                    else if (distance <= stealRange) cost -= 8;
                }
                cost += Random.value * 2;
                if (cost < bestCost) { best = stone; bestCost = cost; }
            }
            return best;
        }

        // The free cell it rates best (BotChoice), less a little for distance, plus a little chance.
        // When no free cell lies beside a rival's stone (the rival has none left on the board), any free
        // cell will do: the stone cannot be confirmed there, but it is counted at the end all the same.
        int PickCell(WalkPlayer player)
        {
            int cell = PickCell(player, board.requireRivalNeighbor);
            return cell < 0 && board.requireRivalNeighbor ? PickCell(player, false) : cell;
        }
        int PickCell(WalkPlayer player, bool needRival)
        {
            var owners = board.Snapshot.Owners;
            int best = -1; double bestScore = double.NegativeInfinity;
            Vector3 here = player.transform.position;
            for (int cell = 0; cell < 64; cell++)
            {
                double score = BotChoice.Score(owners, cell, player.playerId, needRival);
                if (double.IsNegativeInfinity(score) || !CellFree(cell, player)) continue;
                score += -distanceCost * Flat(board.CellCenter(cell, here) - here).magnitude + Random.value * chance;
                if (score > bestScore) { best = cell; bestScore = score; }
            }
            return best;
        }

        // Recognized as empty, and with no stone lying near its middle either (one on a line between
        // cells is not recognized, but a stone dropped there would land on it).
        bool CellFree(int cell, WalkPlayer player)
        {
            if (cell < 0 || cell >= 64 || board.Snapshot.Owners[cell] != 0) return false;
            Vector3 center = board.CellCenter(cell, player.transform.position);
            foreach (var stone in board.stones)
            {
                if (stone == null || stone == player.HeldStone || stone.status != StoneStatus.OnBoard) continue;
                if (Flat(stone.transform.position - center).magnitude < cellClearance) return false;
            }
            return true;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        void OnDisable()
        {
            brains = null;
            if (input == null || input.players == null) return;
            for (int i = 0; i < input.players.Length; i++)
                if (Drives(i) && input.players[i] != null) input.players[i].SetMovement(Vector3.zero);
        }
    }
}
