using System;

namespace TombIDE.Presentation.StartPage;

/// <summary>
/// The groups that the recent projects of the start page are listed in (design V01: "grouped by last opened").
/// </summary>
public enum StartPageGroup
{
	/// <summary>The projects that are open now (V27); an open project is not listed a second time among the recent ones.</summary>
	Open,

	/// <summary>Opened on the day of today.</summary>
	Today,

	/// <summary>Opened on the day before today.</summary>
	Yesterday,

	/// <summary>Opened two to six days ago.</summary>
	ThisWeek,

	/// <summary>Opened longer ago, or never recorded (the list of an older release has no times).</summary>
	Older
}

/// <summary>
/// Tells which group a project of the list belongs to. The days are the days of the calendar in the time zone of the user, so a project opened at 23:50 is "Yesterday" at 00:10.
/// </summary>
public static class StartPageGrouping
{
	/// <summary>The number of days back that "This week" reaches; a project opened a week ago or more is "Older".</summary>
	public const int ThisWeekDays = 6;

	/// <summary>
	/// Tells the group of a project.
	/// </summary>
	/// <param name="lastOpenedUtc">When the project was last opened, or <see langword="null"/> when the list has no time for it.</param>
	/// <param name="now">The current time.</param>
	/// <param name="timeZone">The time zone whose calendar days count.</param>
	/// <returns>The group, which is never <see cref="StartPageGroup.Open"/>.</returns>
	public static StartPageGroup GroupOf(DateTime? lastOpenedUtc, DateTimeOffset now, TimeZoneInfo timeZone)
	{
		if (lastOpenedUtc is not { } opened)
			return StartPageGroup.Older;

		DateTime openedUtc = DateTime.SpecifyKind(opened, DateTimeKind.Utc);
		DateTime openedDay = TimeZoneInfo.ConvertTimeFromUtc(openedUtc, timeZone).Date;
		DateTime today = TimeZoneInfo.ConvertTime(now, timeZone).Date;
		int days = (today - openedDay).Days;

		return days switch
		{
			<= 0 => StartPageGroup.Today,
			1 => StartPageGroup.Yesterday,
			<= ThisWeekDays => StartPageGroup.ThisWeek,
			_ => StartPageGroup.Older
		};
	}
}
