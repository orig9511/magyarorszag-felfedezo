using System.Text;
using Microsoft.Extensions.DependencyInjection;

namespace Momap.DataEngine.Administration;

public sealed record FirstAdminProvisionRequest(string Email, bool EmailVerifiedByOperator);

public static class FirstAdminProvisionCommand
{
    public static FirstAdminProvisionRequest Parse(IEnumerable<string> arguments)
    {
        string? email = null;
        var emailVerified = false;
        var values = arguments.ToArray();
        for (var index = 0; index < values.Length; index++)
        {
            if (values[index] == "--email" && index + 1 < values.Length)
            {
                email = values[++index];
            }
            else if (values[index] == "--confirm-email-verified")
            {
                emailVerified = true;
            }
            else
            {
                throw new ArgumentException("Expected --email <address> and --confirm-email-verified.");
            }
        }

        if (string.IsNullOrWhiteSpace(email) || !emailVerified)
        {
            throw new ArgumentException(
                "Usage: provision-admin --email <address> --confirm-email-verified");
        }

        return new FirstAdminProvisionRequest(email.Trim(), emailVerified);
    }

    public static async Task<Guid> RunAsync(
        IServiceProvider services,
        FirstAdminProvisionRequest request,
        CancellationToken cancellationToken)
    {
        var password = ReadHidden("New administrator password: ");
        var confirmation = ReadHidden("Confirm password: ");
        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The entered passwords do not match.");
        }

        Console.Write("Type BOOTSTRAP to create the first system administrator: ");
        if (!string.Equals(Console.ReadLine(), "BOOTSTRAP", StringComparison.Ordinal))
        {
            throw new OperationCanceledException("Administrator bootstrap was not confirmed.");
        }

        await using var scope = services.CreateAsyncScope();
        var provisioner = scope.ServiceProvider.GetRequiredService<FirstAdminProvisioner>();
        return await provisioner.ProvisionAsync(
            request.Email,
            password,
            request.EmailVerifiedByOperator,
            cancellationToken);
    }

    private static string ReadHidden(string prompt)
    {
        if (Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            throw new InvalidOperationException("Administrator provisioning requires an interactive terminal.");
        }

        Console.Write(prompt);
        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return value.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (value.Length > 0)
                {
                    value.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                value.Append(key.KeyChar);
            }
        }
    }
}
