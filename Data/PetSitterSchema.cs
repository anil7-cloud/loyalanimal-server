
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace LoyalAnimal.Server.Data;

public static class PetSitterSchema
{
    private static readonly HashSet<string> Tables =
        new(StringComparer.Ordinal)
        {
            "PetSitters",
            "PetSitterServices",
            "PetSitterAvailabilities",
            "PetSitterBookings",
            "PetSitterReviews",
            "PetWalkSessions",
            "PetWalkLocations",
            "PetWalkPhotos",
            "PetWalkEvents",
            "PetCareReminders",
            "PetWeightMeasurements",
            "PetAiAnalysisHistories",
            "PetAiVideoJobs"
        };

    public static IReadOnlyList<string> GenerateCommands(
        AppDbContext db)
    {
        var script = db.Database.GenerateCreateScript();

        var commands = new List<string>();
        var found = new HashSet<string>(StringComparer.Ordinal);

        foreach (var statement in script.Split(
            ';', StringSplitOptions.RemoveEmptyEntries))
        {
            var sql = statement.Trim();

            var table = Regex.Match(
                sql,
                @"^CREATE\s+TABLE\s+""?(\w+)""?",
                RegexOptions.IgnoreCase);

            if (table.Success &&
                Tables.Contains(table.Groups[1].Value))
            {
                found.Add(table.Groups[1].Value);

                commands.Add(
                    Regex.Replace(
                        sql,
                        @"^CREATE\s+TABLE\s+",
                        "CREATE TABLE IF NOT EXISTS ",
                        RegexOptions.IgnoreCase) + ";");

                continue;
            }

            var index = Regex.Match(
                sql,
                @"^CREATE\s+(?:UNIQUE\s+)?INDEX\s+.*?\s+ON\s+""?(\w+)""?",
                RegexOptions.IgnoreCase |
                RegexOptions.Singleline);

            if (index.Success &&
                Tables.Contains(index.Groups[1].Value))
            {
                commands.Add(
                    Regex.Replace(
                        sql,
                        @"^CREATE\s+(UNIQUE\s+)?INDEX\s+",
                        "CREATE $1INDEX IF NOT EXISTS ",
                        RegexOptions.IgnoreCase) + ";");
            }
        }

        if (!found.SetEquals(Tables))
        {
            throw new InvalidOperationException(
                "Pet sitter schema is incomplete.");
        }

        return commands;
    }
}
