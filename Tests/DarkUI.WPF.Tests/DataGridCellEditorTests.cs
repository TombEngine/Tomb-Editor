using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>A cell that is edited shows the editor of its column: a themed text box for a text column, and what the column itself makes for every other one.</summary>
[TestClass]
public class DataGridCellEditorTests
{
    public sealed class Item
    {
        public string Text { get; set; } = "a";

        public bool Flag { get; set; } = true;

        public string Choice { get; set; } = "two";
    }

    [TestMethod]
    public void ATextColumnShowsTheTextInAThemedBox()
        => Edit(0, static cell =>
        {
            TextBox box = ElementKit.Descendants(cell).OfType<TextBox>().Single();

            Assert.AreEqual("a", box.Text);
            Assert.AreSame(cell, box.TemplatedParent);
        });

    [TestMethod]
    public void ACheckBoxColumnKeepsItsCheckBox()
        => Edit(1, static cell =>
        {
            Assert.AreEqual(0, ElementKit.Descendants(cell).OfType<TextBox>().Count());
            Assert.AreEqual(true, ElementKit.Descendants(cell).OfType<CheckBox>().Single().IsChecked);
        });

    [TestMethod]
    public void ATemplateColumnShowsItsEditingTemplate()
        => Edit(2, static cell =>
        {
            Assert.AreEqual("two", ElementKit.Descendants(cell).OfType<ComboBox>().Single().SelectedItem);
            Assert.IsFalse(ElementKit.Descendants(cell).OfType<TextBox>().Any(box => box.TemplatedParent == cell));
        });

    private static void Edit(int column, Action<DataGridCell> check)
        => DarkUiTestHost.WithTheme(Theme.Dark, () =>
        {
            var template = (DataTemplate)XamlReader.Parse("""
                <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:s="clr-namespace:System;assembly=System.Runtime">
                    <ComboBox SelectedItem="{Binding Choice}">
                        <ComboBox.ItemsSource>
                            <x:Array xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Type="s:String"><s:String>one</s:String><s:String>two</s:String></x:Array>
                        </ComboBox.ItemsSource>
                    </ComboBox>
                </DataTemplate>
                """);
            var grid = new DataGrid { AutoGenerateColumns = false, CanUserAddRows = false, ItemsSource = new[] { new Item() } };

            grid.Columns.Add(new DataGridTextColumn { Binding = new Binding(nameof(Item.Text)), Width = 80 });
            grid.Columns.Add(new DataGridCheckBoxColumn { Binding = new Binding(nameof(Item.Flag)), Width = 80 });
            grid.Columns.Add(new DataGridTemplateColumn { CellTemplate = new DataTemplate(), CellEditingTemplate = template, Width = 80 });

            var window = new Window { Content = grid, Width = 400, Height = 200, Left = -10000, Top = -10000, ShowActivated = false, ShowInTaskbar = false };

            window.Show();

            try
            {
                ElementKit.Settle();

                DataGridCell cell = ElementKit.Descendants(grid).OfType<DataGridCell>().ElementAt(column);

                cell.IsEditing = true;
                ElementKit.Settle();
                check(cell);

                cell.IsEditing = false;
                ElementKit.Settle();
                Assert.AreEqual(0, ElementKit.Descendants(cell).OfType<TextBox>().Count(), "The box goes with the edit.");
            }
            finally
            {
                window.Close();
            }
        });
}
