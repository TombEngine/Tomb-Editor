using System.Numerics;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests;

[TestClass]
public class AnimatedTextureSetTests
{
	private static readonly WadTexture s_texture = new(ImageC.CreateNew(8, 8));
	private static readonly WadTexture s_otherTexture = new(ImageC.CreateNew(8, 8));

	[TestMethod]
	public void AreSame_ComparesEveryFieldThatIsStored()
	{
		Assert.IsTrue(AnimatedTextureSet.AreSame([Make()], [Make()]));

		var changes = new Func<AnimatedTextureSet, AnimatedTextureSet>[]
		{
			static set => { set.Name = "other"; return set; },
			static set => { set.Fps = 9.0f; return set; },
			static set => { set.UvRotate = 2; return set; },
			static set => { set.AnimationType = AnimatedTextureAnimationType.PFrames; return set; },
			static set => { set.TenUvRotateSpeed = 3.0f; return set; },
			static set => { set.TenUvRotateDirection = 3.0f; return set; },
			static set => { set.Frames[0].Repeat = 5; return set; },
			static set => { set.Frames[0].TexCoord0 = new Vector2(9, 9); return set; },
			static set => { set.Frames[0].Texture = s_otherTexture; return set; },
			static set => { set.Frames.Add(set.Frames[0].Clone()); return set; }
		};

		for (int i = 0; i < changes.Length; i++)
			Assert.IsFalse(AnimatedTextureSet.AreSame([Make()], [changes[i](Make())]), "Change " + i + " must be seen.");

		Assert.IsFalse(AnimatedTextureSet.AreSame([Make()], []), "A set that was removed counts as a change.");
		Assert.IsFalse(AnimatedTextureSet.AreSame([Make(), Make()], [Make()]));
	}

	private static AnimatedTextureSet Make()
	{
		var frame = new AnimatedTextureFrame
		{
			Texture = s_texture,
			TexCoord0 = new Vector2(1, 2),
			TexCoord1 = new Vector2(3, 4),
			TexCoord2 = new Vector2(5, 6),
			TexCoord3 = new Vector2(7, 8),
			Repeat = 2
		};

		return new AnimatedTextureSet { Name = "set", Fps = 8.0f, UvRotate = 1, Frames = [frame] };
	}
}
