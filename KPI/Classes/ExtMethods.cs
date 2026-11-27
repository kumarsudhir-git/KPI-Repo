using System;

namespace KPI.Classes
{
    public static class ExtMethods
    {
        public static string DefaultDateFormat(this DateTime dt)
        {
            return dt.ToString("dd-MM-yyyy");
        }

        public static string DefaultDateTimeFormat(this DateTime dt)
        {
            return dt.ToString("dd-MM-yyyy hh:mm:ss tt");
        }
    }
}