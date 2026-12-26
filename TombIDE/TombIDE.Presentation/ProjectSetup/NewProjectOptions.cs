namespace TombIDE.Presentation.ProjectSetup;

/// <summary>
/// What the composition of the application gives the page of a new project.
/// </summary>
/// <param name="DefaultParentFolder">The folder that new projects are made in until the user picks another: the project folder is a folder of that name below it.</param>
public sealed record NewProjectOptions(string DefaultParentFolder);
