# Attractors: edges that Lara can grab

A review of the branch `Nickelony/Attractors` and a plan. Nothing is built. Read in December 2026: the editor branch at 3bf2b68d9, the engine branch `sezz/attractors` at a50405518. Issue: #729.

An attractor is a line in the level that Lara can hold on to. The editor finds the edges of floors and writes them into the level, and TombEngine uses them for grabbing, hanging and climbing.

## Decision

**Do not import the branch.** Keep the idea and write it again as a step of the TombEngine compiler, after the rework of the room geometry ([room-geometry-rework.md](room-geometry-rework.md)) and when the
engine is ready to read it.

- **The released engine cannot read it.** Attractors sit in the middle of the room data, without a mark. TombEngine 2.0.2 does not expect them, so a level that has them does not load. Only the engine branch
  reads them, and it is not merged.
- **The branch is far behind** (about 1000 commits) and changes files that no longer exist in this form. Its drawing uses the old renderer.
- **It does not need the rework, but it is easier after it.** The rework takes the rules of portals out of `Room`, and edges need exactly these.

## What the branch does

1. For each sector, compare its floor with the floor of the four neighbors, and look for a diagonal step or a triangle portal. A higher side gives an edge.
2. Join edges that meet to chains and loops. At a corner with several edges it takes the one with the right angle, so neighboring ledges do not get mixed up.
3. Remove points in the middle of a straight line.
4. Draw the chains in the 3D view, and write them for each room.

The idea is right, and so is the format: the engine wants chains of points, because Lara moves along them.

## What is missing or wrong

Found by reading, except for the timing.

| What | Effect |
|---|---|
| It runs with every rebuild of a room, for all engines | Work for nothing while editing |
| Joining searches all edges again for each pair | 0.3 seconds for a 32x32 room full of blocks (measured on a busy computer; it grows much faster than the number of edges) |
| Neighbor rooms are not calculated again when a floor beside a portal changes | Edges at portals can be out of date |
| Ghost blocks are ignored | Lara would grab the drawn edge, but stand on the other one |
| Behind a wall portal, the floor portal is looked up in the wrong room | Wrong or missing edges beside portals |
| Every floor portal beside a sector counts as a hole, no matter how deep the floor below is | An edge where there is none |
| When two slopes cross, the whole edge is written, also the half that is below its neighbor | Lara can grab inside the floor |
| Halves of a diagonal step with heights of their own are not known (they are newer than the branch) | Wrong heights |
| A closed loop can still be joined to another chain that touches it at a corner | A path that crosses itself |
| The type is dropped when an attractor is made | Only `Edge` exists; climbable walls (`WallEdge`) are not made |
| Edges placed by hand, the other half of the issue | Not started |

The engine tests steep slopes and part of the space above the edge itself, so the editor does not have to.

## How it should look

- **A class of its own beside the TombEngine compiler**, for example `FloorEdges`. It reads the collision floor that the compiler already works out for each sector (heights, diagonals, ghost blocks), not the drawn
  faces. So it agrees with what Lara stands on, and nothing is stored in `Room`.
- **One method for all four sides**: two heights on this side, two on the other side, and the part where this side is higher. Diagonals inside a sector use the same method.
- **Joining with a lookup from start point to edges**, so the time grows with the number of edges.
- **The 3D view asks the same class**, only while the edges are shown.
- **Only written for an engine version that reads it.** The place in the file is agreed with the engine.
- Tests with small rooms: block, stairs, slope, diagonal, portal in the floor and in the wall, ghost block, flipped room.

## Questions for the engine team

1. When does the engine branch get merged, and is the format final?
2. **Could the engine find the edges itself when it loads a level?** It has the floor data. Then old levels would have them without a new compile, and the editor only needs the ones placed by hand.
3. Does Lara go on along an edge that continues in the next room? Chains end at the border of a room today.

Question 2 decides if the calculation belongs in the editor at all, so it comes before any work here.
