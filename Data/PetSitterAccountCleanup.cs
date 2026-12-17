using Microsoft.EntityFrameworkCore;

namespace LoyalAnimal.Server.Data;

public static class PetSitterAccountCleanup
{
    public static async Task<IReadOnlyList<string>> PrepareAsync(
        AppDbContext db,
        int userId)
    {
        var petIds = db.Pets
            .Where(x => x.OwnerUserId == userId)
            .Select(x => x.Id);

        var sitterIds = db.PetSitters
            .Where(x => x.OwnerUserId == userId)
            .Select(x => x.Id);

        var serviceIds = db.PetSitterServices
            .Where(x => sitterIds.Contains(x.PetSitterId))
            .Select(x => x.Id);

        var bookingIds = db.PetSitterBookings
            .Where(x =>
                x.UserId == userId ||
                petIds.Contains(x.PetId) ||
                sitterIds.Contains(x.PetSitterId) ||
                serviceIds.Contains(x.ServiceId))
            .Select(x => x.Id);

        var walkIds = db.PetWalkSessions
            .Where(x =>
                bookingIds.Contains(x.BookingId) ||
                sitterIds.Contains(x.PetSitterId) ||
                petIds.Contains(x.PetId))
            .Select(x => x.Id);

        var photos = await db.PetWalkPhotos
            .Where(x =>
                walkIds.Contains(x.WalkSessionId) ||
                x.UploadedByUserId == userId)
            .ToListAsync();

        var sitters = await db.PetSitters
            .Where(x => x.OwnerUserId == userId)
            .ToListAsync();

        var prefixes = new List<string>();

        prefixes.AddRange(photos.Select(x =>
            $"loyalanimal/pet-walks/photo_{x.Id}_"));

        prefixes.AddRange(sitters.Select(x =>
            $"loyalanimal/pet-sitters/sitter_{x.Id}_"));

        db.PetWalkPhotos.RemoveRange(photos);

        db.PetWalkLocations.RemoveRange(
            await db.PetWalkLocations
                .Where(x => walkIds.Contains(x.WalkSessionId))
                .ToListAsync());

        db.PetWalkEvents.RemoveRange(
            await db.PetWalkEvents
                .Where(x => walkIds.Contains(x.WalkSessionId))
                .ToListAsync());

        db.PetCareReminders.RemoveRange(
            await db.PetCareReminders
                .Where(x =>
                    x.OwnerUserId == userId ||
                    petIds.Contains(x.PetId) ||
                    (x.BookingId.HasValue &&
                     bookingIds.Contains(x.BookingId.Value)))
                .ToListAsync());

        db.PetSitterReviews.RemoveRange(
            await db.PetSitterReviews
                .Where(x =>
                    x.UserId == userId ||
                    sitterIds.Contains(x.PetSitterId) ||
                    bookingIds.Contains(x.BookingId))
                .ToListAsync());

        db.PetWalkSessions.RemoveRange(
            await db.PetWalkSessions
                .Where(x => walkIds.Contains(x.Id))
                .ToListAsync());

        db.PetSitterBookings.RemoveRange(
            await db.PetSitterBookings
                .Where(x => bookingIds.Contains(x.Id))
                .ToListAsync());

        db.PetSitterAvailabilities.RemoveRange(
            await db.PetSitterAvailabilities
                .Where(x => sitterIds.Contains(x.PetSitterId))
                .ToListAsync());

        db.PetSitterServices.RemoveRange(
            await db.PetSitterServices
                .Where(x => serviceIds.Contains(x.Id))
                .ToListAsync());

        db.PetSitters.RemoveRange(sitters);

        return prefixes.Distinct().ToArray();
    }
}
