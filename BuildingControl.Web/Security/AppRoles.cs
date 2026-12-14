namespace BuildingControl.Web.Security;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Operator = "Operator";
    public const string Technician = "Technician";

    public static readonly string[] All = { Admin, Operator, Technician };

    public static string Display(string role) => role switch
    {
        Admin => "Адміністратор",
        Operator => "Оператор",
        Technician => "Технічний спеціаліст",
        _ => role
    };
}
