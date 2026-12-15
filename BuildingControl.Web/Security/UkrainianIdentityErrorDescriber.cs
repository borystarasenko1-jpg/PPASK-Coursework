using Microsoft.AspNetCore.Identity;

namespace BuildingControl.Web.Security;

// Повідомлення про помилки реєстрації українською
public class UkrainianIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DuplicateUserName(string userName) =>
        Error(nameof(DuplicateUserName), "Користувач " + userName + " уже існує");

    public override IdentityError DuplicateEmail(string email) =>
        Error(nameof(DuplicateEmail), "Email " + email + " уже використовується");

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), "Пароль має містити щонайменше " + length + " символів");

    public override IdentityError PasswordRequiresDigit() =>
        Error(nameof(PasswordRequiresDigit), "Пароль має містити цифру");

    public override IdentityError PasswordRequiresLower() =>
        Error(nameof(PasswordRequiresLower), "Пароль має містити малу латинську літеру");

    private static IdentityError Error(string code, string description) =>
        new() { Code = code, Description = description };
}
