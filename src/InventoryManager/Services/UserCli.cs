using System.Text;

namespace InventoryManager.Services;

/// <summary>
/// Server-side account management — the only way to create or change users.
///
///   inventory-user add &lt;username&gt; [--name "Display Name"]   (prompts for the password)
///   inventory-user passwd &lt;username&gt;                       (prompts for the new password)
///   inventory-user disable &lt;username&gt;  /  enable &lt;username&gt;
///   inventory-user list
///
/// Add --password-stdin to read the password from standard input instead of prompting (for scripts).
/// In Docker:  docker exec -it inventory-manager inventory-user add alice
/// </summary>
public static class UserCli
{
    public static bool IsCliInvocation(string[] args) => args.Length > 0 && args[0] == "user";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserService>();

        var positional = args.Where(a => !a.StartsWith("--")).ToList();
        var fromStdin = args.Contains("--password-stdin");
        var nameIdx = Array.IndexOf(args, "--name");
        var displayName = nameIdx >= 0 && nameIdx + 1 < args.Length ? args[nameIdx + 1] : null;
        if (displayName is not null) positional.Remove(displayName);

        var command = positional.ElementAtOrDefault(0)?.ToLowerInvariant();
        var username = positional.ElementAtOrDefault(1);

        try
        {
            switch (command)
            {
                case "list":
                {
                    var all = await users.ListAsync();
                    if (all.Count == 0) { Console.WriteLine("No users yet. Add one with: inventory-user add <username>"); return 0; }
                    Console.WriteLine($"{"USERNAME",-24} {"NAME",-24} {"STATUS",-9} LAST SIGN-IN (UTC)");
                    foreach (var u in all)
                        Console.WriteLine($"{u.Username,-24} {u.DisplayName ?? "",-24} {(u.IsActive ? "active" : "disabled"),-9} {u.LastLoginUtc?.ToString("yyyy-MM-dd HH:mm") ?? "never"}");
                    return 0;
                }
                case "add":
                {
                    if (Require(username) is { } e1) return e1;
                    if (UserService.ValidateUsername(username) is { } uerr) return Fail(uerr);
                    var password = ReadNewPassword(fromStdin);
                    if (password is null) return 1;
                    var (user, err) = await users.CreateAsync(username!, password, displayName);
                    if (user is null) return Fail(err!);
                    Console.WriteLine($"Created user '{user.Username}'.");
                    return 0;
                }
                case "passwd":
                {
                    if (Require(username) is { } e2) return e2;
                    var password = ReadNewPassword(fromStdin);
                    if (password is null) return 1;
                    if (await users.SetPasswordAsync(username!, password) is { } err) return Fail(err);
                    Console.WriteLine($"Password changed for '{username}'. Their existing sessions were signed out.");
                    return 0;
                }
                case "disable":
                case "enable":
                {
                    if (Require(username) is { } e3) return e3;
                    if (await users.SetActiveAsync(username!, command == "enable") is { } err) return Fail(err);
                    Console.WriteLine($"User '{username}' {command}d.{(command == "disable" ? " Their sessions were signed out." : "")}");
                    return 0;
                }
                default:
                    PrintUsage();
                    return command is null or "help" or "--help" ? 0 : 1;
            }
        }
        catch (Exception ex)
        {
            return Fail(ex.Message);
        }
    }

    private static int? Require(string? username)
    {
        if (!string.IsNullOrWhiteSpace(username)) return null;
        PrintUsage();
        return 1;
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine("Error: " + message);
        return 1;
    }

    private static void PrintUsage() => Console.WriteLine("""
        Manage Inventory users (this is the only way to create or change accounts).

          inventory-user add <username> [--name "Display Name"]   Create a user (prompts for password)
          inventory-user passwd <username>                        Set a new password
          inventory-user disable <username>                       Block sign-in (history is kept)
          inventory-user enable <username>                        Allow sign-in again
          inventory-user list                                     Show all users

          --password-stdin   Read the password from standard input instead of prompting.

        Example (Docker):  docker exec -it inventory-manager inventory-user add alice
        """);

    private static string? ReadNewPassword(bool fromStdin)
    {
        string? password;
        if (fromStdin || Console.IsInputRedirected)
        {
            password = Console.In.ReadLine();
        }
        else
        {
            password = ReadHidden("Password: ");
            var confirm = ReadHidden("Confirm password: ");
            if (password != confirm) { Console.Error.WriteLine("Error: passwords don't match."); return null; }
        }
        if (UserService.ValidatePassword(password) is { } err) { Console.Error.WriteLine("Error: " + err); return null; }
        return password;
    }

    private static string ReadHidden(string prompt)
    {
        Console.Write(prompt);
        var sb = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace) { if (sb.Length > 0) sb.Length--; continue; }
            if (!char.IsControl(key.KeyChar)) sb.Append(key.KeyChar);
        }
        Console.WriteLine();
        return sb.ToString();
    }
}
