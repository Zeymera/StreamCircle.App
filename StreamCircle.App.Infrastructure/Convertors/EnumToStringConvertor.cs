using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace StreamCircle.App.Infrastructure.Convertors;
public class EnumToStringConvertor<TEnum> : ValueConverter<TEnum, string> where TEnum : struct, Enum
{
    public EnumToStringConvertor()
        : base(
            v => v.ToString(),
            v => Enum.Parse<TEnum>(v, true))
    {
    }
}
