namespace TombLib.LevelData.SectorEnums;

/// <summary>
/// Hard-coded sector face type.
/// </summary>
public enum SectorFace : byte
{
	Wall_PositiveZ_QA = 0, //
	Wall_NegativeZ_QA = 1, //
	Wall_NegativeX_QA = 2, // Floor1
	Wall_PositiveX_QA = 3, //
	Wall_Diagonal_QA = 4,  //

	Wall_PositiveZ_Floor2 = 5,
	Wall_NegativeZ_Floor2 = 6,
	Wall_NegativeX_Floor2 = 7,
	Wall_PositiveX_Floor2 = 8,
	Wall_Diagonal_Floor2 = 9,

	Wall_PositiveZ_Middle = 10,
	Wall_NegativeZ_Middle = 11,
	Wall_NegativeX_Middle = 12,
	Wall_PositiveX_Middle = 13,
	Wall_Diagonal_Middle = 14,

	Wall_PositiveZ_WS = 15, //
	Wall_NegativeZ_WS = 16, //
	Wall_NegativeX_WS = 17, // Ceiling1
	Wall_PositiveX_WS = 18, //
	Wall_Diagonal_WS = 19,  //

	Wall_PositiveZ_Ceiling2 = 20,
	Wall_NegativeZ_Ceiling2 = 21,
	Wall_NegativeX_Ceiling2 = 22,
	Wall_PositiveX_Ceiling2 = 23,
	Wall_Diagonal_Ceiling2 = 24,

	Floor = 25,
	Floor_Triangle2 = 26,
	Ceiling = 27,
	Ceiling_Triangle2 = 28,

	Wall_PositiveZ_Floor3 = 29,
	Wall_NegativeZ_Floor3 = 30,
	Wall_NegativeX_Floor3 = 31,
	Wall_PositiveX_Floor3 = 32,
	Wall_Diagonal_Floor3 = 33,

	Wall_PositiveZ_Ceiling3 = 34,
	Wall_NegativeZ_Ceiling3 = 35,
	Wall_NegativeX_Ceiling3 = 36,
	Wall_PositiveX_Ceiling3 = 37,
	Wall_Diagonal_Ceiling3 = 38,

	Wall_PositiveZ_Floor4 = 39,
	Wall_NegativeZ_Floor4 = 40,
	Wall_NegativeX_Floor4 = 41,
	Wall_PositiveX_Floor4 = 42,
	Wall_Diagonal_Floor4 = 43,

	Wall_PositiveZ_Ceiling4 = 44,
	Wall_NegativeZ_Ceiling4 = 45,
	Wall_NegativeX_Ceiling4 = 46,
	Wall_PositiveX_Ceiling4 = 47,
	Wall_Diagonal_Ceiling4 = 48,

	Wall_PositiveZ_Floor5 = 49,
	Wall_NegativeZ_Floor5 = 50,
	Wall_NegativeX_Floor5 = 51,
	Wall_PositiveX_Floor5 = 52,
	Wall_Diagonal_Floor5 = 53,

	Wall_PositiveZ_Ceiling5 = 54,
	Wall_NegativeZ_Ceiling5 = 55,
	Wall_NegativeX_Ceiling5 = 56,
	Wall_PositiveX_Ceiling5 = 57,
	Wall_Diagonal_Ceiling5 = 58,

	Wall_PositiveZ_Floor6 = 59,
	Wall_NegativeZ_Floor6 = 60,
	Wall_NegativeX_Floor6 = 61,
	Wall_PositiveX_Floor6 = 62,
	Wall_Diagonal_Floor6 = 63,

	Wall_PositiveZ_Ceiling6 = 64,
	Wall_NegativeZ_Ceiling6 = 65,
	Wall_NegativeX_Ceiling6 = 66,
	Wall_PositiveX_Ceiling6 = 67,
	Wall_Diagonal_Ceiling6 = 68,

	Wall_PositiveZ_Floor7 = 69,
	Wall_NegativeZ_Floor7 = 70,
	Wall_NegativeX_Floor7 = 71,
	Wall_PositiveX_Floor7 = 72,
	Wall_Diagonal_Floor7 = 73,

	Wall_PositiveZ_Ceiling7 = 74,
	Wall_NegativeZ_Ceiling7 = 75,
	Wall_NegativeX_Ceiling7 = 76,
	Wall_PositiveX_Ceiling7 = 77,
	Wall_Diagonal_Ceiling7 = 78,

	Wall_PositiveZ_Floor8 = 79,
	Wall_NegativeZ_Floor8 = 80,
	Wall_NegativeX_Floor8 = 81,
	Wall_PositiveX_Floor8 = 82,
	Wall_Diagonal_Floor8 = 83,

	Wall_PositiveZ_Ceiling8 = 84,
	Wall_NegativeZ_Ceiling8 = 85,
	Wall_NegativeX_Ceiling8 = 86,
	Wall_PositiveX_Ceiling8 = 87,
	Wall_Diagonal_Ceiling8 = 88,

	Wall_PositiveZ_Floor9 = 89,
	Wall_NegativeZ_Floor9 = 90,
	Wall_NegativeX_Floor9 = 91,
	Wall_PositiveX_Floor9 = 92,
	Wall_Diagonal_Floor9 = 93,

	Wall_PositiveZ_Ceiling9 = 94,
	Wall_NegativeZ_Ceiling9 = 95,
	Wall_NegativeX_Ceiling9 = 96,
	Wall_PositiveX_Ceiling9 = 97,
	Wall_Diagonal_Ceiling9 = 98,

	// The walls of a diagonal step where its halves cross: where the step half is above the main half of the floor, and below the main half of the ceiling.
	Wall_Diagonal_QA_Reverse = 99,
	Wall_Diagonal_WS_Reverse = 100,

	Count
}
