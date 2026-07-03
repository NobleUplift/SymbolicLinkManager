using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace SymbolicLinkManager.Json
{
	public enum LinkValidityEnum
	{
		Unknown = 0,
		Valid = 1,
		Invalid = 2
	}

	public enum LinkTypeEnum
	{
		None = 0,
		File = 1,
		Directory = 2,
		Hard = 3,
		Junction = 4
	}

	public enum LinkAttributeEnum
	{
		None = 0,
		Hidden = 1,
		System = 2
	}

	public class LinkPair: INotifyPropertyChanged
	{
		public event PropertyChangedEventHandler PropertyChanged;
		public string Link { get; set; }
		public string Target { get; set; }
		private int _linkValidity;
		public int LinkValidity
		{
			get => _linkValidity;
			set
			{
				if (_linkValidity != value)
				{
					_linkValidity = value;
					PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LinkValidity)));
				}
			}
		}
		private int _targetValidity;

		public int TargetValidity
		{
			get => _targetValidity;
			set
			{
				if (_targetValidity != value)
				{
					_targetValidity = value;
					PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TargetValidity)));
				}
			}
		}
		public int LinkType { get; set; } // Use LinkType enum
		public int LinkAttribute { get; set; } // Use LinkAttribute enum

		public LinkPair()
		{
		}

		public void Validate()
		{
			try
			{
				bool linkValid = false;
				bool targetValid = false;

				switch (LinkType)
				{
					case (int)LinkTypeEnum.File:
						linkValid = File.Exists(Link) && IsReparsePoint(Link);
						targetValid = File.Exists(Target);
						break;
					case (int)LinkTypeEnum.Directory:
					case (int)LinkTypeEnum.Junction:
						linkValid = Directory.Exists(Link) && IsReparsePoint(Link);
						targetValid = Directory.Exists(Target);
						break;
					case (int)LinkTypeEnum.Hard:
						linkValid = File.Exists(Link);
						targetValid = File.Exists(Target);
						break;
					default:
						break;
				}

				LinkValidity = linkValid ? (int)LinkValidityEnum.Valid : (int)LinkValidityEnum.Invalid;
				TargetValidity = targetValid ? (int)LinkValidityEnum.Valid : (int)LinkValidityEnum.Invalid;
			}
			catch
			{
				LinkValidity = (int)LinkValidityEnum.Invalid;
				TargetValidity = (int)LinkValidityEnum.Invalid;
			}
		}

		private static bool IsReparsePoint(string path)
		{
			try
			{
				if (!File.Exists(path) && !Directory.Exists(path)) return false;
				return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
			}
			catch { return false; }
		}
	}
}
