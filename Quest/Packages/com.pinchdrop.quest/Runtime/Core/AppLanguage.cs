namespace PinchDrop.Core
{
    public enum AppLanguage
    {
        Chinese,
        English
    }

    public static class LanguageExtensions
    {
        public static string Text(this AppLanguage language, string chinese, string english)
        {
            return language == AppLanguage.Chinese ? chinese : english;
        }
    }
}
