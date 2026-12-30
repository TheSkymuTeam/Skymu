using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Data.Converters;

namespace Skymu.Converters
{
	public class BoolToDoubleConverter : IValueConverter
	{
		public double TrueValue { get; set; }
		public double FalseValue { get; set; }

		public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
			value is true ? TrueValue : FalseValue;

		public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
			throw new NotImplementedException();
	}
}
