using Core.ViewModels;
using OxyPlot;
using OxyPlot.Series;
using System.Globalization;
using System.Windows.Data;

namespace Desktop;

public sealed class ChartConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var model = new PlotModel { PlotMargins = new OxyThickness(0), PlotAreaBorderThickness = new OxyThickness(0) };
        if (value is not IEnumerable<SliceRow> rows) return model;
        var pie = new PieSeries
        {
            InnerDiameter = 0.62, Stroke = OxyColors.White, StrokeThickness = 2,
            InsideLabelFormat = null, OutsideLabelFormat = null, StartAngle = -90,
            TrackerFormatString = "{1} · {3:0.0}%"
        };
        foreach (var row in rows)
            pie.Slices.Add(new PieSlice(row.Data.Name, row.Data.Value / 100.0) { Fill = OxyColor.Parse(row.Data.Color) });
        if (pie.Slices.Count > 0) model.Series.Add(pie);
        return model;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
