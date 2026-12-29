#nullable enable

using System;
using System.Windows;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.ViewModels;

namespace TombLib.WPF.Views;

public partial class InputBoxWindow : DialogView
{
    public InputBoxWindow()
    {
        InitializeComponent();
        DataObject.AddPastingHandler(textBox_Value, HandlePasting);
    }

    // By itself, the box takes only the first line, and it can cut an emoji of several parts at the limit.
    private void HandlePasting(object sender, DataObjectPastingEventArgs e)
    {
        if (DataContext is not InputBoxWindowViewModel { MaxLength: > 0 and var maxLength } || e.DataObject.GetData(DataFormats.UnicodeText, true) is not string text)
            return;

        int room = maxLength - (textBox_Value.Text.Length - textBox_Value.SelectionLength);
        string line = SingleLineText.Fit(text, Math.Max(room, 0));

        if (line.Length == 0)
            e.CancelCommand();
        else
            e.DataObject = new DataObject(DataFormats.UnicodeText, line);
    }
}
