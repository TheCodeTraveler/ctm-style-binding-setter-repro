using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Maui.Dispatching;

const string frameKept = "frame-kept";
const string setterApplied = "setter-applied";
const double frameValue = 86.39;
const double styleValue = -66;

var expected = ReadExpectedOutcome(args);

// A Binding's source change reaches the target through the target's dispatcher; a console app has none
DispatcherProvider.SetCurrent(new ImmediateDispatcherProvider());

var controlsVersion = typeof(BindableObject).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
Console.WriteLine($"Microsoft.Maui.Controls.dll {controlsVersion}");
Console.WriteLine("Every line: the step -> Label.Rotation after it; the Rotation values that PropertyChanged reported during it.");

var bindingSource = new ValueSource(styleValue);
var scenario1 = new Probe("1. A value written at handler specificity (how CTM writes animation frames), then a Style whose setter is a Binding (-66)");
scenario1.Step("label.SetValueFromRenderer(Rotation, 86.39)", () => scenario1.View.SetValueFromRenderer(VisualElement.RotationProperty, frameValue));
var afterBindingStyle = scenario1.Step("label.Style = Style { Setter Rotation = Binding(-66) }", () => scenario1.View.Style = Styles.WithBinding(bindingSource));
scenario1.Step("label.SetValueFromRenderer(Rotation, 0)", () => scenario1.View.SetValueFromRenderer(VisualElement.RotationProperty, 0d));
scenario1.Step("source.Value = 12", () => bindingSource.Value = 12);

var scenario2 = new Probe("2. Control: the same Style setter with a plain value -66");
scenario2.Step("label.SetValueFromRenderer(Rotation, 86.39)", () => scenario2.View.SetValueFromRenderer(VisualElement.RotationProperty, frameValue));
var afterPlainStyle = scenario2.Step("label.Style = Style { Setter Rotation = -66 }", () => scenario2.View.Style = Styles.WithValue(styleValue));
scenario2.Step("label.SetValueFromRenderer(Rotation, 0)", () => scenario2.View.SetValueFromRenderer(VisualElement.RotationProperty, 0d));

var scenario3 = new Probe("3. dotnet/maui#16569's shape: a VisualState setter (Rotation 10) is active, then a Style whose setter is a Binding (-66), then the state is left");
Styles.AddRotatedState(scenario3.View);
scenario3.Step("VisualStateManager.GoToState(label, \"Rotated\")", () => VisualStateManager.GoToState(scenario3.View, Styles.RotatedState));
scenario3.Step("label.Style = Style { Setter Rotation = Binding(-66) }", () => scenario3.View.Style = Styles.WithBinding(new ValueSource(styleValue)));
scenario3.Step("VisualStateManager.GoToState(label, \"Normal\")", () => VisualStateManager.GoToState(scenario3.View, Styles.NormalState));

var actual = Classify(afterBindingStyle);
var plainSetterWasApplied = afterPlainStyle.Rotation == styleValue && afterPlainStyle.NotifiedValues.Contains(styleValue);

Console.WriteLine();
Console.WriteLine($"Scenario 1 result: {actual}");
Console.WriteLine($"Scenario 2 (plain setter) applied -66 with PropertyChanged: {plainSetterWasApplied}");
Console.WriteLine($"Expected scenario 1 result: {expected}");

if (actual != expected)
{
	Console.WriteLine($"FAIL: scenario 1 was {actual}, expected {expected}");
	return 1;
}

if (!plainSetterWasApplied)
{
	Console.WriteLine("FAIL: the plain-setter control did not apply -66 with PropertyChanged");
	return 1;
}

Console.WriteLine("PASS");
return 0;

static string ReadExpectedOutcome(string[] args)
{
	var index = Array.IndexOf(args, "--expect");
	if (index < 0 || index + 1 >= args.Length || args[index + 1] is not (frameKept or setterApplied))
	{
		Console.Error.WriteLine($"Usage: --expect <{frameKept}|{setterApplied}>");
		Environment.Exit(2);
	}

	return args[index + 1];
}

static string Classify(StepResult afterStyle)
{
	if (afterStyle.Rotation == frameValue && afterStyle.NotifiedValues.Count is 0)
	{
		return frameKept;
	}

	if (afterStyle.Rotation == styleValue && afterStyle.NotifiedValues.Contains(styleValue))
	{
		return setterApplied;
	}

	return "unclassified";
}

readonly record struct StepResult(double Rotation, IReadOnlyList<double> NotifiedValues);

static class Styles
{
	public const string NormalState = "Normal";
	public const string RotatedState = "Rotated";

	public static Style WithBinding(ValueSource source) => new(typeof(Label))
	{
		Setters = { new Setter { Property = VisualElement.RotationProperty, Value = new Binding(nameof(ValueSource.Value), BindingMode.OneWay, source: source) } }
	};

	public static Style WithValue(double value) => new(typeof(Label))
	{
		Setters = { new Setter { Property = VisualElement.RotationProperty, Value = value } }
	};

	public static void AddRotatedState(Label label)
	{
		var rotated = new VisualState { Name = RotatedState };
		rotated.Setters.Add(new Setter { Property = VisualElement.RotationProperty, Value = 10d });
		VisualStateManager.SetVisualStateGroups(label, [new VisualStateGroup { Name = "CommonStates", States = { new VisualState { Name = NormalState }, rotated } }]);
	}
}

sealed class Probe
{
	readonly List<double> notifiedValues = [];

	public Probe(string title)
	{
		Console.WriteLine();
		Console.WriteLine(title);
		View.PropertyChanged += RecordRotationChange;
	}

	public Label View { get; } = new();

	public StepResult Step(string description, Action action)
	{
		notifiedValues.Clear();
		action();
		var notified = notifiedValues.Count is 0 ? "none" : string.Join(", ", notifiedValues.Select(Format));
		Console.WriteLine($"  {description,-62} -> Rotation {Format(View.Rotation)}; PropertyChanged: {notified}");
		return new StepResult(View.Rotation, notifiedValues.ToArray());
	}

	static string Format(double value) => value.ToString(CultureInfo.InvariantCulture);

	void RecordRotationChange(object? sender, PropertyChangedEventArgs e)
	{
		if (string.Equals(e.PropertyName, nameof(VisualElement.Rotation), StringComparison.Ordinal))
		{
			notifiedValues.Add(View.Rotation);
		}
	}
}

sealed class ValueSource(double value) : INotifyPropertyChanged
{
	double currentValue = value;

	public event PropertyChangedEventHandler? PropertyChanged;

	public double Value
	{
		get => currentValue;
		set
		{
			currentValue = value;
			OnPropertyChanged();
		}
	}

	void OnPropertyChanged([CallerMemberName] string? propertyName = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

sealed class ImmediateDispatcherProvider : IDispatcherProvider
{
	readonly ImmediateDispatcher dispatcher = new();

	public IDispatcher? GetForCurrentThread() => dispatcher;
}

sealed class ImmediateDispatcher : IDispatcher
{
	public bool IsDispatchRequired => false;

	public bool Dispatch(Action action)
	{
		action();
		return true;
	}

	public bool DispatchDelayed(TimeSpan delay, Action action) => throw new NotSupportedException("Not used by this repro");

	public IDispatcherTimer CreateTimer() => throw new NotSupportedException("Not used by this repro");
}
