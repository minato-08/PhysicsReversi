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
        [Tooltip("Not reaching the stone or the cell in this long, the bot gives it up and chooses again.")]
        [Min(1)] public float giveUpSeconds = 12;

        public PlayMode Mode => MatchMode.Chosen ?? mode;
        // Whether the bot plays players[index] of LocalWalkInput. The person plays black (index 0) against it.
        public bool Drives(int index) => Mode == PlayMode.BotDemo || (Mode == PlayMode.VersusBot && index == 1);

        enum Step { Think, Fetch, Lift, Carry, Settle, Place }
        sealed class Brain
        {
            public Step step;
            public float wait;
            public CarryStone stone;
            public int cell = -1;
            public bool backing;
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
                    b.cell = PickCell(player);
                    if (b.cell >= 0) { b.step = Step.Carry; b.backing = false; b.elapsed = b.stuck = 0; b.lastPosition = player.transform.position; }
                    else b.wait = Pause(aimSeconds);
                    break;

                case Step.Carry:
                {
                    if (player.HeldStone == null) { Rethink(b, player); break; }
                    // Someone else got there first, or it cannot get there: stop and think again.
                    if (!CellFree(b.cell, player) || (b.elapsed += dt) > giveUpSeconds) { Aim(b); break; }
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
            }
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
        int PickCell(WalkPlayer player)
        {
            var owners = board.Snapshot.Owners;
            int best = -1; double bestScore = double.NegativeInfinity;
            Vector3 here = player.transform.position;
            for (int cell = 0; cell < 64; cell++)
            {
                double score = BotChoice.Score(owners, cell, player.playerId, board.requireRivalNeighbor);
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
