using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reflection;
using System.Text;
using System.Windows.Input;

namespace TombEditor.Tests.Infrastructure;

/// <summary>What view models announced, step by step, in the order in which it happened.</summary>
internal sealed class ReactionLog
{
    private readonly StringBuilder _text = new();

    private string? _last;
    private int _count;

    /// <summary>Starts a step; nothing is written before the first one.</summary>
    /// <param name="step">What happens.</param>
    public void Begin(string step)
    {
        Flush();
        _text.Append(_text.Length == 0 ? string.Empty : "\n").Append("== ").Append(step).Append('\n');
    }

    /// <summary>Writes a reaction; the same one several times in a row is counted.</summary>
    /// <param name="reaction">The reaction.</param>
    public void Add(string reaction)
    {
        if (_text.Length == 0)
            return;

        if (reaction != _last)
            Flush();

        (_last, _count) = (reaction, _count + 1);
    }

    /// <summary>Adds several reactions.</summary>
    /// <param name="reactions">The reactions, in their order.</param>
    public void AddRange(IEnumerable<string> reactions)
    {
        foreach (string reaction in reactions)
            Add(reaction);
    }

    /// <summary>Writes what a view model announces from now on: its properties, and the changes of the lists that it shows.</summary>
    /// <param name="panel">The name that the reactions are written with.</param>
    /// <param name="model">The view model.</param>
    public void Follow(string panel, object? model)
    {
        Assert.IsNotNull(model, panel);
        ((INotifyPropertyChanged)model).PropertyChanged += (_, e) =>
        {
            // The preview of an animation runs on a timer.
            if (e.PropertyName?.StartsWith("Preview", StringComparison.Ordinal) != true || e.PropertyName == "PreviewBackground")
                Add(panel + "." + e.PropertyName);
        };

        foreach (PropertyInfo property in model.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(static property => typeof(IEnumerable).IsAssignableFrom(property.PropertyType)))
        {
            if (property.GetValue(model) is INotifyCollectionChanged list)
                list.CollectionChanged += (_, e) => Add(panel + "." + property.Name + " " + e.Action);
        }
    }

    /// <summary>Writes too when the commands of a view model can run or no longer run, and what the items of its lists announce.</summary>
    /// <param name="panel">The name that the reactions are written with.</param>
    /// <param name="model">The view model.</param>
    public void FollowCommandsAndItems(string panel, object model)
    {
        foreach (PropertyInfo property in model.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(static property => property.GetIndexParameters().Length == 0))
        {
            if (typeof(ICommand).IsAssignableFrom(property.PropertyType) && property.GetValue(model) is ICommand command)
                command.CanExecuteChanged += (_, _) => Add($"{panel}.{property.Name} {command.CanExecute(null)}");

            if (!typeof(INotifyCollectionChanged).IsAssignableFrom(property.PropertyType) || property.GetValue(model) is not IEnumerable list)
                continue;

            foreach (INotifyPropertyChanged item in list.OfType<INotifyPropertyChanged>())
                item.PropertyChanged += (_, e) => Add($"{panel}.{property.Name} item {e.PropertyName}");
        }
    }

    public override string ToString()
    {
        Flush();

        return _text.ToString();
    }

    private void Flush()
    {
        if (_last is not null)
            _text.Append(_last).Append(_count > 1 ? " x" + _count : string.Empty).Append('\n');

        (_last, _count) = (null, 0);
    }
}
