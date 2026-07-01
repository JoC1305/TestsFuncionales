using System.Text.RegularExpressions;
using Vogen;

namespace Api.Domain.ValueObjects;

[ValueObject(typeof(string))]
public partial class Email
{
    private static readonly Regex EmailRegex = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase
    );

    private static Validation Validate(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Validation.Invalid("El email no puede estar vacío.");
        }

        return EmailRegex.IsMatch(value)
            ? Validation.Ok
            : Validation.Invalid("El formato del email no es válido.");
    }
}
