using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.RoomProperties;

public partial class RoomPropertiesWindow : DialogView
{
	public RoomPropertiesWindow()
	{
		InitializeComponent();
		Loaded += (_, _) => WindowConfiguration.ConfigureWindow(this, Editor.Instance.Configuration, "FormRoomProperties");
		Closed += (_, _) =>
		{
			if (DataContext is RoomPropertiesWindowViewModel vm)
				vm.Dispose();
		};
	}
}
