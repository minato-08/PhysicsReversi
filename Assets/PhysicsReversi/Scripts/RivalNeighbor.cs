namespace PhysicsReversi
{
    // Trial (2026-11-30): a stone may only be confirmed in a cell next to a rival's stone, diagonals
    // included. owners is a recognized board (BoardRules.Snapshot.Owners): 0 empty, 1 black, 2 white.
    public static class RivalNeighbor
    {
        public static bool Has(int[] owners, int cell, int owner)
        {
            if (owners == null || cell < 0 || cell >= 64 || (owner != 1 && owner != 2)) return false;
            int rival = 3 - owner, x = cell % 8, z = cell / 8;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nx > 7 || nz < 0 || nz > 7) continue;
                    if (owners[nz * 8 + nx] == rival) return true;
                }
            return false;
        }
    }
}
