using Nickelony.CodeKit.LanguageFeatures.Completion;
using System.Windows.Media;

namespace TombLib.Scripting.UI.ClassicScript.Completion;

internal static class ClassicScriptCompletionIconProvider
{
	private static readonly ImageSource? SectionImage = new ImageSourceConverter()
		.ConvertFromString("pack://application:,,,/TombLib.Scripting.UI;component/ClassicScript/Resources/Icons/Section.png") as ImageSource;

	private static readonly ImageSource? OldCommandImage = new ImageSourceConverter()
		.ConvertFromString("pack://application:,,,/TombLib.Scripting.UI;component/ClassicScript/Resources/Icons/OldCommand.png") as ImageSource;

	private static readonly ImageSource? NewCommandImage = new ImageSourceConverter()
		.ConvertFromString("pack://application:,,,/TombLib.Scripting.UI;component/ClassicScript/Resources/Icons/NewCommand.png") as ImageSource;

	private static readonly ImageSource? ConstantImage = new ImageSourceConverter()
		.ConvertFromString("pack://application:,,,/TombLib.Scripting.UI;component/ClassicScript/Resources/Icons/Constant.png") as ImageSource;

	private static readonly ImageSource? DirectiveImage = new ImageSourceConverter()
		.ConvertFromString("pack://application:,,,/TombLib.Scripting.UI;component/ClassicScript/Resources/Icons/Directive.png") as ImageSource;

	public static ImageSource? GetImage(CompletionItem item) => item.Kind.Identifier switch
	{
		"Section" => SectionImage,
		"OldCommand" => OldCommandImage,
		"NewCommand" => NewCommandImage,
		"Directive" => DirectiveImage,
		_ => ConstantImage,
	};
}
