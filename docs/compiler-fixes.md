# Level compiler fixes

Fixes to the level compilers that change what a recompiled level contains. Each entry names the cause, the fix, the
engines it affects and what changes in an existing level when it is compiled again. The classic compiler is
`TombLib/TombLib/LevelData/Compilers` (TR1 to TR5, TRNG and the TRX targets); the TombEngine compiler is
`TombLib/TombLib/LevelData/Compilers/TombEngine`.

## Corner values of triangulated floors and ceilings are clamped to 0..15

- Issue: none (found by reading the code).
- Engines: TR3, TR4, TR5, TRNG and the TRX targets (every game with triangulated floor data).
- Cause: a triangulated floor or ceiling stores four corner values in one word, four bits each, unsigned (0 to 15
  clicks); TRX reads them as `(tilt_data >> (i * 4)) & 0xF` in `Room_ReadTriangulation`. Each triangle also has its
  own 5-bit signed offset. When a corner value was out of range, `TriangleCollisionGetUnsigned` warned and clamped it
  with `Math.Max(Math.Min(value, 0), 15)`, which is always 15, so a value below zero became 15 instead of 0.
- Fix: `Math.Clamp(value, 0, 15)`.
- What changes in existing levels: nothing in practice. The compiler measures every corner value from the lowest
  corner of a floor (the highest corner of a ceiling), so a value is never below zero, and a value above 15 was and
  still is written as 15 (with the "Triangle is too steep" warning). The fix keeps the clamp right if that ever
  changes.
