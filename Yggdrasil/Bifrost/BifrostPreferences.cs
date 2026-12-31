/*==========================================================*/
// Bifrost copyright © OmegaAOL and EAZY BLACK, 2026.
// For any inquiries, email hackersword666@gmail.com.
/*==========================================================*/
// License: https://opensource.org/licenses/MIT
// SPDX-License-Identifier: MIT
/*==========================================================*/

using System;

namespace Yggdrasil.Bifrost
{
	/// <summary>
	/// Provides Bifrost preference values through host-supplied delegates.
	/// </summary>
	public static class BifrostPreferences
	{
		public static Func<string, string, string> GetString { get; set; }
		public static Func<string, bool, bool> GetBool { get; set; }
	}
}
