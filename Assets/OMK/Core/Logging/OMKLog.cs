using System;

namespace OMK.Core
{
    public enum OMKLogLevel
    {
        Debug = 0,
        Info = 1,
        Warning = 2,
        Error = 3,
        Off = 4
    }

    /// <summary>
    /// Centralized structured logger. Every message is emitted as
    /// [OMK][&lt;tag&gt;][&lt;level&gt;] message. Filtering is controlled by <see cref="MinLevel"/>,
    /// which the bootstrap sets from <see cref="OMKConfiguration.minLogLevel"/>.
    /// </summary>
    public static class OMKLog
    {
        public static OMKLogLevel MinLevel = OMKLogLevel.Info;

        public static void Debug(string tag, string message)
        {
            if (MinLevel <= OMKLogLevel.Debug)
                UnityEngine.Debug.Log(Format(tag, "DBG", message));
        }

        public static void Info(string tag, string message)
        {
            if (MinLevel <= OMKLogLevel.Info)
                UnityEngine.Debug.Log(Format(tag, "INF", message));
        }

        public static void Warning(string tag, string message)
        {
            if (MinLevel <= OMKLogLevel.Warning)
                UnityEngine.Debug.LogWarning(Format(tag, "WRN", message));
        }

        public static void Error(string tag, string message)
        {
            if (MinLevel <= OMKLogLevel.Error)
                UnityEngine.Debug.LogError(Format(tag, "ERR", message));
        }

        public static void Error(string tag, string message, Exception exception)
        {
            if (MinLevel <= OMKLogLevel.Error)
                UnityEngine.Debug.LogError(Format(tag, "ERR", message + " | " + exception.GetType().Name + ": " + exception.Message));
        }

        static string Format(string tag, string level, string message)
        {
            return "[OMK][" + tag + "][" + level + "] " + message;
        }
    }
}
