using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.RoomProperties;

public partial class RoomPropertiesWindow : DialogView
{
	public RoomPropertiesWindow()
	{
		InitializeComponent();
		Closed += (_, _) =>
		{
			if (DataContext is RoomPropertiesWindowViewModel vm)
				vm.Dispose();
		};
	}
}
