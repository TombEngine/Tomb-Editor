# Attractors: edges that Lara can grab

A review of the branch `Nickelony/Attractors` and a plan. Nothing is built. Read in December 2026: the editor branch at 3bf2b68d9, the engine branch `sezz/attractors` at a50405518. Issue: #729.

An attractor is a line in the level that Lara can hold on to. The editor finds the edges of floors and writes them into the level, and TombEngine uses them for grabbing, hanging and climbing.

## Decision

**Do not import the branch.** Keep the idea and write it again as a step of the TombEngine compiler, after the rework of the room geometry ([room-geometry-rework.md](room-geometry-rework.md)) and when the
engine is ready to read it.

- **The released engine cannot read it.** Attractors sit in the middle of the room data, without a mark. TombEngine 2.0.2 does not expect them, so a level that has them does not load. Only the engine branch
  reads them, and it is not merged.
- **The engine work may go on with someone else.** Nobody knows yet when it will be finished. Ask who has it, and start here only when it is close to a merge.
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

## What the engine branch can do

Read in `sezz/attractors` (last merged with `develop` in March 2026). No newer port was found in the engine's repository; forks were not looked at.

- **Two types exist: `Edge` and `WallEdge`** (climbable wall: lines above each other, 256 units apart). Poles, swing bars, zip lines, tightropes and pinnacles are only names in a comment.
- **An attractor is a line of points anywhere in space.** It has no link to a sector, so the edge can have any direction and height. A slope that is too steep is refused.
- **It can move.** Bridges make their own attractor and take it with them, also when they turn. The engine already uses this for bridges, so not every attractor comes from the level file.
- **It looks in neighbor rooms for something to grab**, but Lara does not go from one line to the next yet ("Find connecting attractors" is still to do).
- **Not finished:** corners, climbing up and down walls and some space tests are marked as not working or to do.
- **Ladders** are something else: the branch `sezz/true-ladders` has a first ladder object, last changed in March 2024. It does not use attractors.

## Brushes and divided sectors

This is the best reason for attractors: edges inside a sector, or at an angle, can become grabbable without new rules in the engine for each shape.

| Move | What it needs besides the line |
|---|---|
| Grab, hang | Free space behind Lara: floor deep enough below the edge, ceiling above it |
| Pull up | A floor to stand on in front of the edge, at most 128 units above or below it |
| Vault from the ground | The same, and enough room above that floor |

So Lara could **hang on a brush that is only drawn, but not climb onto it**. For that, the brush needs collision. Until then, no edges should be made for brushes without collision.

## How it should look

- **A class of its own beside the TombEngine compiler**, for example `FloorEdges`. It takes the surfaces that Lara can stand on, not the drawn faces, and does not know where they come from. The first
  source is the collision floor that the compiler already works out for each sector (heights, diagonals, ghost blocks). Divided sectors and brushes become further sources. Nothing is stored in `Room`.
- **One method for all four sides**: two heights on this side, two on the other side, and the part where this side is higher. Diagonals inside a sector use the same method.
- **Keep the idea of the joining step.** It works on points and angles, not on sectors, so it also fits brushes. The search for edges is tied to sectors and is written again.
- **Joining with a lookup from start point to edges**, so the time grows with the number of edges.
- **The 3D view asks the same class**, only while the edges are shown.
- **Only written for an engine version that reads it.** The place in the file is agreed with the engine.
- Tests with small rooms: block, stairs, slope, diagonal, portal in the floor and in the wall, ghost block, flipped room.

## Questions for the engine team

1. When does the engine branch get merged, and is the format final?
2. **Could the engine find the edges of normal sectors itself when it loads a level?** It has the floor data. Then old levels would have them without a new compile, and the editor only needs brushes and
   the ones placed by hand.
3. Will Lara go on along an edge that continues in the next room or on another shape? Chains end at the border of a room today.

Question 2 decides how much of the calculation belongs in the editor, so it comes before any work here.
