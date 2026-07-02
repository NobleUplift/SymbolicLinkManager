using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;

namespace SymbolicLinkManager.Converters
{
	/**
	 * 
	 * ADD RIGHT-CLICK COPY PATH TO DROPDOWNS
	 *
	 */
	public class BoolToHideConverter : IValueConverter
	{
		public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
		{
			if (value is bool hidden)
			{
				return hidden ? "Unhide Link" : "Hide Link";
			}
			return "Hide Link";
		}

		public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
		{
			throw new NotImplementedException();
		}
	}
}
