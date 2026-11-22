using Nickelony.CodeKit.LanguageFeatures.Completion;
using System.Windows.Media;

namespace TombLib.Scripting.UI.TRX.Completion;

internal static class TRXCompletionIconProvider
{
	private static readonly ImageSource? s_arrayImage = new ImageSourceConverter()
		.ConvertFromString("pack://application:,,,/TombLib.Scripting.UI;component/TRX/Resources/Icons/Array.png") as ImageSource;

	private static readonly ImageSource? s_constantImage = new ImageSourceConverter()
		.ConvertFromString("pack://application:,,,/TombLib.Scripting.UI;component/TRX/Resources/Icons/Constant.png") as ImageSource;

	private static readonly ImageSource? s_propertyImage = new ImageSourceConverter()
		.ConvertFromString("pack://application:,,,/TombLib.Scripting.UI;component/TRX/Resources/Icons/Property.png") as ImageSource;

	public static ImageSource? GetImage(CompletionItem item) => item.Kind.Identifier switch
	{
		"Array" => s_arrayImage,
		"Property" => s_propertyImage,
		"Constant" => s_constantImage,
		_ => null,
	};
}
