using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using Kii.Core;

namespace Kii.UI;

public static class Ui
{
    public static void Fit(Window window,double width,double height)
    {
        window.Width=Math.Min(width,SystemParameters.WorkArea.Width-24);
        window.Height=Math.Min(height,SystemParameters.WorkArea.Height-24);
        window.MinWidth=Math.Min(window.MinWidth,window.Width);
        window.MinHeight=Math.Min(window.MinHeight,window.Height);
    }
    public static Brush Brush(string hex) => ThemeManager.Brush(hex);
    public static TextBlock Text(string text, double size = 13, string color = "#213C43", bool bold = false) {var block=new TextBlock { Text = text, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };ThemeManager.Bind(block,TextBlock.ForegroundProperty,color);return block;}
    public static TextBlock Icon(string glyph, double size = 17, string color = "#168B7D") {var block=new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = size, VerticalAlignment = VerticalAlignment.Center };ThemeManager.Bind(block,TextBlock.ForegroundProperty,color);return block;}
    public static StackPanel Stack(params UIElement[] elements) { var s = new StackPanel(); foreach (var e in elements) s.Children.Add(e); return s; }
    public static StackPanel Row(params UIElement[] elements) { var s = Stack(elements); s.Orientation = Orientation.Horizontal; return s; }
    public static Border Card(UIElement content, double padding = 22) {var card=new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(padding), Child = content };ThemeManager.Bind(card,Border.BackgroundProperty,"White");ThemeManager.Bind(card,Border.BorderBrushProperty,"#E3EAEC");return card;}
    public static Border Pill(string text, string bg = "#E7F4EE", string fg = "#25816B") {var pill=new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(8,4,8,4), HorizontalAlignment = HorizontalAlignment.Left, Child = Text(text, 11, fg, true) };ThemeManager.Bind(pill,Border.BackgroundProperty,bg);return pill;}
    public static Button Button(string text, Action action, bool primary = false, string? tooltip = null)
    {
        var b = new Button { Content = text, Style = (Style)Application.Current.FindResource(primary ? "Primary" : typeof(Button)), ToolTip = tooltip };
        b.Click += (_, _) => Safe(action); return b;
    }
    public static void Safe(Action action) { try { action(); } catch (Exception ex) { MessageBox.Show(ex.Message, "Не удалось выполнить действие", MessageBoxButton.OK, MessageBoxImage.Warning); } }
    public static bool Confirm(string message, string title = "КИИ") => MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    public static ScrollViewer Scroll(UIElement content) => new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0,0,8,8) };
    public static Grid Columns(UIElement left, UIElement right, double leftWeight = 1, double rightWeight = 1, double gap = 18)
    {
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(leftWeight, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(gap) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(rightWeight, GridUnitType.Star) });
        g.Children.Add(left); Grid.SetColumn(right, 2); g.Children.Add(right); return g;
    }
    public static UIElement Gap(double height = 16) => new Border { Height = height };
    public static StackPanel Section(string title, params UIElement[] children) { var s = Stack(Text(title, 14, bold:true), Gap(16)); foreach (var c in children) s.Children.Add(c); return s; }
    public static StackPanel Field(string title, FrameworkElement control)
    {
        var label = Text(title, 11, "#72858B"); label.Margin = new Thickness(0,0,0,6); var s = Stack(label, control); s.Margin = new Thickness(0,0,0,15); System.Windows.Automation.AutomationProperties.SetName(control, title); return s;
    }
    public static DataGrid GridView() => new() { IsReadOnly = true };
    public static FrameworkElement Advanced(params Button[] actions)
    {
        var panel=new WrapPanel();foreach(var action in actions){action.Margin=new Thickness(0,0,8,7);panel.Children.Add(action);}
        return new Expander{Header="Дополнительно",Content=panel,Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Top};
    }
    public static DataGridTextColumn WrappedColumn(string header,string binding,double width)
    {
        var c=Column(header,binding,width);var style=new Style(typeof(TextBlock),c.ElementStyle);style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.None));style.Setters.Add(new Setter(TextBlock.TextWrappingProperty,TextWrapping.Wrap));style.Setters.Add(new Setter(FrameworkElement.MaxHeightProperty,140d));c.ElementStyle=style;return c;
    }
    public static DataGridTextColumn Column(string header, string binding, double width = 140)
    {
        var style = new Style(typeof(TextBlock)); style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis)); style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new Binding(binding)));
        return new DataGridTextColumn { Header = header, Binding = new Binding(binding) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged }, Width = width < 0 ? new DataGridLength(-width, DataGridLengthUnitType.Star) : new DataGridLength(width), MinWidth = 75, ElementStyle = style };
    }
    public static DataGridComboBoxColumn ChoiceColumn(string title, string property, IEnumerable<string> values, double width = 150) => new() { Header = title, ItemsSource = values, SelectedItemBinding = new Binding(property) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged }, Width = width, MinWidth = 100 };
    public static DataGridTemplateColumn StatusColumn(string title = "СТАТУС")
    {
        var pill = new FrameworkElementFactory(typeof(Border)); pill.SetValue(Border.CornerRadiusProperty, new CornerRadius(5)); pill.SetValue(Border.PaddingProperty, new Thickness(8,4,8,4)); pill.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left); pill.SetBinding(Border.BackgroundProperty, new Binding("Status") { Converter = new StatusBrushConverter() });
          var text = new FrameworkElementFactory(typeof(TextBlock)); text.SetBinding(TextBlock.TextProperty, new Binding("Status")); text.SetValue(TextBlock.FontSizeProperty, 11d); text.SetResourceReference(TextBlock.ForegroundProperty,"Palette_365D58"); pill.AppendChild(text);
        return new DataGridTemplateColumn { Header = title, CellTemplate = new DataTemplate { VisualTree = pill }, Width = 165, SortMemberPath = "Status" };
    }
}
public sealed class StatusBrushConverter : IValueConverter
{
    public object Convert(object value, Type t, object p, CultureInfo c) => Ui.Brush(value?.ToString() switch { "Выполнена" or "Завершено" or "Активен" or "Закрыт" => "#E6F4ED", "Черновик" or "Архив" or "Отменена" => "#EEF1F2", "На проверке" or "Устранение несоответствий" => "#FFF1D8", _ => "#EAF1FB" });
    public object ConvertBack(object v, Type t, object p, CultureInfo c) => throw new NotSupportedException();
}
public sealed class Donut : FrameworkElement
{
    public List<(double Value, string Color)> Segments { get; set; } = new();
    public string Center { get; set; } = "";
    public string Caption { get; set; } = "";
    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var center = new Point(ActualWidth/2, ActualHeight/2); var radius = Math.Min(ActualWidth, ActualHeight)/2-12;
        var total = Segments.Sum(s => s.Value); double angle = -90;
        dc.DrawEllipse(null, new Pen(Ui.Brush("#EEF3F3"), 22), center, radius, radius);
        if (total > 0) foreach (var s in Segments.Where(s => s.Value > 0)) {
            double sweep = s.Value/total*359.99, end = angle + sweep;
            Point At(double a) => new(center.X + radius*Math.Cos(a*Math.PI/180), center.Y + radius*Math.Sin(a*Math.PI/180));
            var geometry = new StreamGeometry(); using (var ctx = geometry.Open()) { ctx.BeginFigure(At(angle), false, false); ctx.ArcTo(At(end), new Size(radius,radius), 0, sweep>180, SweepDirection.Clockwise, true, false); }
            dc.DrawGeometry(null, new Pen(Ui.Brush(s.Color), 22), geometry); angle = end;
        }
        void Label(string value, double size, double y, string color) {
            var ft = new FormattedText(value, CultureInfo.GetCultureInfo("ru-RU"), FlowDirection.LeftToRight, new Typeface("Segoe UI"), size, Ui.Brush(color), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            dc.DrawText(ft, new Point(center.X-ft.Width/2,center.Y+y));
        }
        Label(Center,32,-27,"#213C43"); Label(Caption,11,15,"#7A8F94");
    }
}
