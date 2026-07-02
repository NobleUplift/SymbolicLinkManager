using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace SymbolicLinkManager.Converters
{
	public class IntEqualsConverter : IValueConverter
	{
		// Converts int value to bool by comparing with ConverterParameter
		public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
		{
			if (value == null || parameter == null)
				return false;

			int intValue;
			int paramValue;

			if (int.TryParse(value.ToString(), out intValue) && int.TryParse(parameter.ToString(), out paramValue))
			{
				return intValue == paramValue;
			}
			return false;
		}

		// Converts bool back to int (checked = param, unchecked = value)
		public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		{
			if (value is bool b && b && parameter != null)
			{
				int paramValue;
				if (int.TryParse(parameter.ToString(), out paramValue))
					return paramValue;
			}
			return Binding.DoNothing;
		}
	}
}
