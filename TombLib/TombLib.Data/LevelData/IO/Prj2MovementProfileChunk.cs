#nullable enable

using TombLib.IO;

namespace TombLib.LevelData.IO;

/// <summary>
/// Writes and reads the movement profile of the level settings (<see cref="LevelSettings.MovementProfile"/>) as a chunk of the level settings of a PRJ2 file.
/// </summary>
/// <remarks>
/// The chunk is written only when the profile differs from <see cref="MovementProfile.Default"/>, so the file of a level that keeps the defaults has the same
/// bytes as before the setting existed. The gaps of the rope and the pole came later and are written only when they differ from their default, for the same reason. Each value is a child chunk of its own: a value that a file does not have keeps its default, and a reader skips a value
/// that it does not know.
/// </remarks>
internal static class Prj2MovementProfileChunk
{
    /// <summary>Writes the profile, unless it is the default one.</summary>
    /// <param name="chunkIO">The writer, inside the chunk of the level settings.</param>
    /// <param name="profile">The profile.</param>
    public static void Write(ChunkWriter chunkIO, MovementProfile profile)
    {
        if (profile == MovementProfile.Default)
            return;

        using (chunkIO.WriteChunk(Prj2Chunks.MovementProfile, long.MaxValue))
        {
            chunkIO.WriteChunkInt(Prj2Chunks.MovementStepHeight, profile.StepHeight);
            chunkIO.WriteChunkInt(Prj2Chunks.MovementClimbHeight, profile.ClimbHeight);
            chunkIO.WriteChunkInt(Prj2Chunks.MovementCrawlHeight, profile.CrawlHeight);
            chunkIO.WriteChunkInt(Prj2Chunks.MovementHeadroom, profile.Headroom);
            chunkIO.WriteChunkInt(Prj2Chunks.MovementSwimHeight, profile.SwimHeight);
            chunkIO.WriteChunkInt(Prj2Chunks.MovementSafeDropHeight, profile.SafeDropHeight);
            chunkIO.WriteChunkInt(Prj2Chunks.MovementWaterExitHeight, profile.WaterExitHeight);
            chunkIO.WriteChunkFloat(Prj2Chunks.MovementLandingGap, profile.LandingGap);
            chunkIO.WriteChunkFloat(Prj2Chunks.MovementGrabGap, profile.GrabGap);
            chunkIO.WriteChunkInt(Prj2Chunks.MovementJumpLandingRise, profile.JumpLandingRise);
            chunkIO.WriteChunkInt(Prj2Chunks.MovementJumpGrabRise, profile.JumpGrabRise);

            if (profile.RopeGap != MovementProfile.Default.RopeGap)
                chunkIO.WriteChunkFloat(Prj2Chunks.MovementRopeGap, profile.RopeGap);

            if (profile.PoleGap != MovementProfile.Default.PoleGap)
                chunkIO.WriteChunkFloat(Prj2Chunks.MovementPoleGap, profile.PoleGap);

            chunkIO.WriteChunkEnd();
        }
    }

    /// <summary>Reads the profile from its chunk, starting from the default one.</summary>
    /// <param name="chunkIO">The reader, at the children of the chunk of the profile.</param>
    /// <returns>The profile.</returns>
    public static MovementProfile Read(ChunkReader chunkIO)
    {
        MovementProfile profile = MovementProfile.Default;

        chunkIO.ReadChunks((id, size) =>
        {
            if (id == Prj2Chunks.MovementStepHeight)
                profile = profile with { StepHeight = chunkIO.ReadChunkInt(size) };
            else if (id == Prj2Chunks.MovementClimbHeight)
                profile = profile with { ClimbHeight = chunkIO.ReadChunkInt(size) };
            else if (id == Prj2Chunks.MovementCrawlHeight)
                profile = profile with { CrawlHeight = chunkIO.ReadChunkInt(size) };
            else if (id == Prj2Chunks.MovementHeadroom)
                profile = profile with { Headroom = chunkIO.ReadChunkInt(size) };
            else if (id == Prj2Chunks.MovementSwimHeight)
                profile = profile with { SwimHeight = chunkIO.ReadChunkInt(size) };
            else if (id == Prj2Chunks.MovementSafeDropHeight)
                profile = profile with { SafeDropHeight = chunkIO.ReadChunkInt(size) };
            else if (id == Prj2Chunks.MovementWaterExitHeight)
                profile = profile with { WaterExitHeight = chunkIO.ReadChunkInt(size) };
            else if (id == Prj2Chunks.MovementLandingGap)
                profile = profile with { LandingGap = chunkIO.ReadChunkFloat(size) };
            else if (id == Prj2Chunks.MovementGrabGap)
                profile = profile with { GrabGap = chunkIO.ReadChunkFloat(size) };
            else if (id == Prj2Chunks.MovementJumpLandingRise)
                profile = profile with { JumpLandingRise = chunkIO.ReadChunkInt(size) };
            else if (id == Prj2Chunks.MovementJumpGrabRise)
                profile = profile with { JumpGrabRise = chunkIO.ReadChunkInt(size) };
            else if (id == Prj2Chunks.MovementRopeGap)
                profile = profile with { RopeGap = chunkIO.ReadChunkFloat(size) };
            else if (id == Prj2Chunks.MovementPoleGap)
                profile = profile with { PoleGap = chunkIO.ReadChunkFloat(size) };
            else
                return false;

            return true;
        });

        return profile;
    }
}
