namespace PhysicsReversi
{
    // How the bot (2026-12-01) rates putting a stone of its color on a cell. owners is a recognized
    // board (BoardRules.Snapshot.Owners): 0 empty, 1 black, 2 white. A plain rating on purpose: the bot
    // is meant to be beatable (SPEC.md, "Bot"). Distance and chance are added by the caller.
    public static class BotChoice
    {
        public const double Impossible = double.NegativeInfinity;
        // Rival stones that would be captured if owner's stone lay on cell: every straight line of
        // rival stones, in the eight directions, closed at its far end by one of owner's stones.
        public static int Flips(int[] owners, int cell, int owner)
        {
            if (owners == null || cell < 0 || cell >= 64 || (owner != 1 && owner != 2)) return 0;
            int rival = 3 - owner, total = 0, x0 = cell % 8, z0 = cell / 8;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int run = 0, x = x0 + dx, z = z0 + dz;
                    while (x >= 0 && x < 8 && z >= 0 && z < 8 && owners[z * 8 + x] == rival) { run++; x += dx; z += dz; }
                    if (run > 0 && x >= 0 && x < 8 && z >= 0 && z < 8 && owners[z * 8 + x] == owner) total += run;
                }
            return total;
        }
        // Impossible for a taken cell, or for one where the stone could not be confirmed (needRival:
        // only next to a rival's stone, WalkBoardRecognition.requireRivalNeighbor). Otherwise one point
        // per stone it would capture, two more in a corner, a little more on an edge.
        public static double Score(int[] owners, int cell, int owner, bool needRival)
        {
            if (owners == null || cell < 0 || cell >= 64 || owners[cell] != 0) return Impossible;
            if (needRival && !RivalNeighbor.Has(owners, cell, owner)) return Impossible;
            int x = cell % 8, z = cell / 8;
            bool edgeX = x == 0 || x == 7, edgeZ = z == 0 || z == 7;
            return Flips(owners, cell, owner) + (edgeX && edgeZ ? 2 : edgeX || edgeZ ? .3 : 0);
        }
        // How much the bot wants to knock a rival's confirmed stone out of cell with a throw (decided
        // 2026-12-01: corners first, then edges): 2 in a corner, 1 on an edge, 0 elsewhere.
        public static double KnockRating(int cell)
        {
            if (cell < 0 || cell >= 64) return Impossible;
            int x = cell % 8, z = cell / 8;
            bool edgeX = x == 0 || x == 7, edgeZ = z == 0 || z == 7;
            return edgeX && edgeZ ? 2 : edgeX || edgeZ ? 1 : 0;
        }
    }
}
