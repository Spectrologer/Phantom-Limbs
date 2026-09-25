using System;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace PhantomLimbsProjectors
{
    // Every lookup into vanilla or CE internals goes through here: one warning when a target is gone, cached delegates for hot paths.
    public static class Reflect
    {
        public static MethodInfo Method(Type type, string name, string consequence, Type[] parameters = null)
        {
            MethodInfo method = AccessTools.Method(type, name, parameters);
            if (method == null)
            {
                Missing(type, name, consequence);
            }
            return method;
        }

        public static FieldInfo Field(Type type, string name, string consequence)
        {
            FieldInfo field = AccessTools.Field(type, name);
            if (field == null)
            {
                Missing(type, name, consequence);
            }
            return field;
        }

        // Open delegate: for instance methods the instance is the first parameter.
        public static TDelegate Delegate<TDelegate>(MethodInfo method) where TDelegate : class
        {
            if (method == null)
            {
                return null;
            }
            try
            {
                return System.Delegate.CreateDelegate(typeof(TDelegate), method) as TDelegate;
            }
            catch (ArgumentException e)
            {
                Log.Warning("[Phantom Limbs] " + method.DeclaringType?.Name + "." + method.Name + " no longer matches " + typeof(TDelegate).Name + ": " + e.Message);
                return null;
            }
        }

        public static T StaticValue<T>(Type type, string name, string consequence) where T : class
        {
            return Field(type, name, consequence)?.GetValue(null) as T;
        }

        private static void Missing(Type type, string member, string consequence)
        {
            Log.Warning("[Phantom Limbs] " + type.Name + "." + member + " not found; " + consequence + ".");
        }
    }
}
