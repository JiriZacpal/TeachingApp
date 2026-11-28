using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;

namespace TeachingApp.Desktop.Controls;

/// <summary>Displays Czech dates with two-digit days and months, while retaining the native calendar.</summary>
public sealed class FormattedDatePicker : DatePicker
{
    public FormattedDatePicker()
    {
        Language = XmlLanguage.GetLanguage("cs-CZ");
        SelectedDateFormat = DatePickerFormat.Short;
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        FormatDate();
    }

    protected override void OnSelectedDateChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectedDateChanged(e);
        FormatDate();
    }

    protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnLostKeyboardFocus(e);
        FormatDate();
    }

    private void FormatDate()
    {
        if (SelectedDate is { } date)
            SetCurrentValue(TextProperty, date.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
    }
}
