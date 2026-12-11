namespace Athathi.Models.Enums;

/// <summary>
/// The roles a user can have on the platform.
/// The names are also the role names stored by ASP.NET Identity.
/// </summary>
public enum UserRole
{
    Customer = 1,
    Vendor = 2,
    Admin = 3
}
