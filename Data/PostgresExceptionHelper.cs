using Npgsql;

namespace PulperiaBarrio.Data;

internal static class PostgresExceptionHelper
{
    public static PostgresException? Find(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgresException)
            {
                return postgresException;
            }
        }

        return null;
    }
}
