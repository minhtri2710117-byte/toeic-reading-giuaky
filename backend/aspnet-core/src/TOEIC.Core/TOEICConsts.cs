using TOEIC.Debugging;

namespace TOEIC;

public class TOEICConsts
{
    public const string LocalizationSourceName = "TOEIC";

    public const string ConnectionStringName = "Default";

    public const bool MultiTenancyEnabled = false;

    /// <summary>Mã sinh viên dùng làm tiền tố của bộ thẻ (Tags) trong file Word đề thi: [2380602324_TAG].</summary>
    public const string ExamTagPrefix = "2380602324";


    /// <summary>
    /// Default pass phrase for SimpleStringCipher decrypt/encrypt operations
    /// </summary>
    public static readonly string DefaultPassPhrase =
        DebugHelper.IsDebug ? "gsKxGZ012HLL3MI5" : "478cd7bb163242288f10bb81b451189b";
}
