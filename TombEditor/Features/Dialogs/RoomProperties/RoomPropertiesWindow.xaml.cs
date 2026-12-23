using TombEditor.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.RoomProperties;

public partial class RoomPropertiesWindow : DialogView
{
	public RoomPropertiesWindow()
	{
		InitializeComponent();
		Loaded += (_, _) => SettingsWindowPlacementStore.Remember(this, Editor.Instance.Settings, "RoomProperties");
		Closed += (_, _) =>
		{
			if (DataContext is RoomPropertiesWindowViewModel vm)
				vm.Dispose();
		};
	}
}
