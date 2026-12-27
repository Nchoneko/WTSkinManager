using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;

namespace WtSkin.WinUI
{
    // Simple vector emblems drawn in a 20-unit square. No game font required.
    public sealed class VehicleTitle : Grid
    {
        private const string Disc = "M10,0 A10,10 0 1 0 10,20 A10,10 0 1 0 10,0 Z ";
        private const string Star = "M10,0 L12.4,7 20,7 14,11.7 16.3,19 10,14.5 3.7,19 6,11.7 0,7 7.6,7 Z ";
        private static readonly (string Token, string Shape)[] Shapes =
        {
            ("✪", Disc + Star),
            ("▞", "M0,0 H20 V20 H0 Z M1,1 H10 V10 H1 Z M10,10 H19 V19 H10 Z"),
            ("▼", "M0,3 H5 V10 Z M7,3 H13 V14 L10,18 7,14 Z M15,3 H20 L15,10 Z"),
            ("✫", Disc + "M2,9 A8,8 0 0 1 18,9 H15 A5,5 0 0 0 5,9 Z M2,11 H5 A5,5 0 0 0 9,15 V18 A8,8 0 0 1 2,11 Z M18,11 H15 A5,5 0 0 1 11,15 V18 A8,8 0 0 0 18,11 Z M10,6 L11,9 14,9 12,11 13,14 10,12 7,14 8,11 6,9 9,9 Z"),
            ("⦿", Disc + "M10,2 A8,8 0 1 0 10,18 A8,8 0 1 0 10,2 Z M10,6 A4,4 0 1 0 10,14 A4,4 0 1 0 10,6 Z"),
            ("🏆", "M4,1 H16 V2 H20 Q20,11 14,11 L11,14 V17 H15 V20 H5 V17 H9 V14 L6,11 Q0,11 0,2 H4 Z M4,4 H2 Q2,8 5,9 Z M16,4 H18 Q18,8 15,9 Z"),
            ("🌩", "M7,14 H3 A3,3 0 0 1 3,8 Q3,4 6,4 Q10,-2 15,5 Q20,5 20,10 Q20,14 16,14 H13 L16,10 H13 L15,7 H8 Z M9,8 H13 L11,11 H14 L7,20 L9,13 H7 Z"),
            (NameMap.ChinaMark, "M6.00,3.75 L7.43,8.03 11.94,8.07 8.32,10.75 9.67,15.06 6.00,12.44 2.33,15.06 3.68,10.75 0.06,8.07 4.57,8.03 Z" +
                "M10.60,4.10 L11.15,2.55 9.86,1.52 11.50,1.56 12.08,0.02 12.55,1.60 14.19,1.67 12.84,2.60 13.28,4.19 11.97,3.19 Z" +
                "M15.19,7.66 L16.57,6.77 16.18,5.17 17.46,6.21 18.86,5.35 18.26,6.88 19.52,7.94 17.87,7.85 17.25,9.38 16.83,7.78 Z" +
                "M15.19,12.34 L16.83,12.22 17.25,10.62 17.87,12.15 19.52,12.06 18.26,13.12 18.86,14.65 17.46,13.79 16.18,14.83 16.57,13.23 Z" +
                "M10.60,15.90 L11.97,16.81 13.28,15.81 12.84,17.40 14.19,18.33 12.55,18.40 12.08,19.98 11.50,18.44 9.86,18.48 11.15,17.45 Z"),
            ("⊞", "M0,0 H20 V20 H0 Z M5,0 H15 V5 H20 V15 H15 V20 H5 V15 H0 V5 H5 Z"),
            ("✚", Disc + "M8,3 H12 V8 H17 V12 H12 V17 H8 V12 H3 V8 H8 Z"),
            ("❮", "M0,10 L20,3 17,7 8,10 17,13 20,17 Z M13,10 L20,8 20,12 Z"),
            // Modern German emblem has curved arms and an open centre.
            (NameMap.BundeswehrMark,
                "M4.6,0 H6.8 Q8.1,3.7 8.4,8.4 Q3.7,8.1 0,6.8 V4.6 Q3.1,5.8 6.2,6.2 Q5.8,3.1 4.6,0 Z " +
                "M15.4,0 H13.2 Q11.9,3.7 11.6,8.4 Q16.3,8.1 20,6.8 V4.6 Q16.9,5.8 13.8,6.2 Q14.2,3.1 15.4,0 Z " +
                "M4.6,20 H6.8 Q8.1,16.3 8.4,11.6 Q3.7,11.9 0,13.2 V15.4 Q3.1,14.2 6.2,13.8 Q5.8,16.9 4.6,20 Z " +
                "M15.4,20 H13.2 Q11.9,16.3 11.6,11.6 Q16.3,11.9 20,13.2 V15.4 Q16.9,14.2 13.8,13.8 Q14.2,16.9 15.4,20 Z"),
            ("✛", "M0,5 H5 V0 H7 V7 H0 Z M13,0 H15 V5 H20 V7 H13 Z M0,13 H7 V20 H5 V15 H0 Z M13,13 H20 V15 H15 V20 H13 Z"),
            ("☀", "M4,18 A6,6 0 0 1 16,18 Z M9,10 L7,1 H13 L11,10 Z M5,12 L1,6 5,4 7,11 Z M13,11 L15,4 19,6 15,12 Z M0,13 L4,15 3,18 H0 Z M20,13 L16,15 17,18 H20 Z"),
            ("◇", "M0,10 L10,0 20,10 10,20 Z M2,10 L5,7 5,13 Z M7,5 L9,3 9,17 7,15 Z M11,3 L13,5 13,15 11,17 Z M15,7 L18,10 15,13 Z"),
            ("☮", Disc + "M9,2 A8,8 0 0 0 3,14 L7,11 V8 H9 Z M11,2 A8,8 0 0 1 17,14 L13,11 V8 H11 Z M4,16 A8,8 0 0 0 16,16 L11,13 H9 Z"),
            ("⬟", "M10,0 L20,7 16,19 4,19 0,7 Z M10,4 L16,8 14,16 6,16 4,8 Z"),
            ("➲", Disc + "M10,2 A8,8 0 1 0 10,18 A8,8 0 1 0 10,2 Z M6,4 L12,8 H6 Z M6,9 H16 V11 H6 Z M6,12 H12 L6,16 Z")
        };

        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
            nameof(Text), typeof(string), typeof(VehicleTitle),
            new PropertyMetadata("", (sender, args) => ((VehicleTitle)sender).Update(args.NewValue as string ?? "")));
        public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
        private readonly TextBlock label = new() { FontWeight = Microsoft.UI.Text.FontWeights.SemiBold };
        private readonly Microsoft.UI.Xaml.Shapes.Path outline = new() { Width = 20, Height = 20 };
        private readonly Viewbox icon = new() { Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
        public Brush Foreground { get => label.Foreground; set => label.Foreground = value; }
        public bool Secondary
        {
            get => label.FontWeight.Weight == Microsoft.UI.Text.FontWeights.Normal.Weight;
            set => label.FontWeight = value ? Microsoft.UI.Text.FontWeights.Normal : Microsoft.UI.Text.FontWeights.SemiBold;
        }
        public double FontSize
        {
            get => label.FontSize;
            set { label.FontSize = value; ResizeIcon(); }
        }

        private void ResizeIcon()
        {
            icon.Height = icon.Width = (Text ?? "").StartsWith(NameMap.ChinaMark, StringComparison.Ordinal)
                ? FontSize * 1.2 : FontSize;
        }
        public TextWrapping TextWrapping { get => label.TextWrapping; set => label.TextWrapping = value; }
        public TextTrimming TextTrimming { get => label.TextTrimming; set => label.TextTrimming = value; }

        public VehicleTitle()
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition());
            SetColumn(label, 1);
            icon.Child = outline;
            outline.SetBinding(Microsoft.UI.Xaml.Shapes.Shape.FillProperty, new Microsoft.UI.Xaml.Data.Binding
            {
                Source = label,
                Path = new PropertyPath(nameof(TextBlock.Foreground))
            });
            Children.Add(icon);
            Children.Add(label);
        }

        private void Update(string text)
        {
            icon.Visibility = Visibility.Collapsed;
            label.Text = text;
            foreach (var mark in Shapes)
            {
                if (!text.StartsWith(mark.Token, StringComparison.Ordinal)) continue;
                outline.Data = (Geometry)XamlBindingHelper.ConvertValue(typeof(Geometry), mark.Shape);
                ResizeIcon();
                icon.Margin = new Thickness(0, 0, 3, 0);
                icon.Visibility = Visibility.Visible;
                label.Text = text.Substring(mark.Token.Length);
                break;
            }
        }
    }
}
