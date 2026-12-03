using System;
using System.Collections.Generic;
using System.Reflection;

namespace DisplayHaacks
{
    // The game's types live in Assembly-CSharp, which the mod does not reference at run time.
    // Reaching them by name keeps the mod loading even if a game or toolkit update moves something;
    // a missing piece just logs a warning instead of crashing.
    internal static class GameApi
    {
        private static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();

        // Nested types use '+', for example "DQ8MR.Mods.Toolkit.MiscScreen+Option".
        public static Type Find(string name)
        {
            Type found;
            if (types.TryGetValue(name, out found)) return found;
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                string asmName = asm.GetName().Name;
                if (asmName != "Assembly-CSharp" && asmName != "Assembly-CSharp-firstpass") continue;
                found = asm.GetType(name);
                if (found != null) break;
            }
            types[name] = found;
            return found;
        }
    }
}
