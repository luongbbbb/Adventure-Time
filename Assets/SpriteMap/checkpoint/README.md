# Signal Cairn

One original top-down checkpoint prop. World placement preview terrain is illustrative.

Use the individual transparent PNGs, or slice the 480 × 144 PNG into 48 × 48 cells without gaps. The rows from the top are inactive (one cell), activate (ten cells), and active (eight cells). The upper-left is the coordinate origin; attach the shared ground pivot at (24, 38) on each cell.

Show inactive/000 until the player's checkpoint event. Play activate/000–009 once at 12 fps. The final frame is identical to active/000. To avoid holding that first pose twice, move directly to active/001 after activation/009, then cycle active/000–007 at 12 fps. Use nearest-neighbor texture filtering. Implement the save and gameplay behavior in your project.
