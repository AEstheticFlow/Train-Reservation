using RailOpt.Domain.Entities;
using RailOpt.Domain.Enums;

namespace RailOpt.Domain.Rules;

public static class SeatNumberingRules
{
    public const int DefaultSeatsPerRow = 4;

    /// <summary>
    /// Generates physical seats for a carriage starting after <paramref name="startingSeatNumber"/> (1-based global seat number).
    /// </summary>
    public static List<Seat> GenerateSeatsForCarriage(int carriageId, int capacity, int startingSeatNumber, int seatsPerRow = DefaultSeatsPerRow)
    {
        if (capacity <= 0)
            throw new DomainException("Carriage capacity must be positive.");
        if (startingSeatNumber <= 0)
            throw new DomainException("Starting seat number must be positive.");
        if (seatsPerRow <= 0)
            throw new DomainException("Seats per row must be positive.");

        var seats = new List<Seat>(capacity);
        for (var i = 0; i < capacity; i++)
        {
            var row = (i / seatsPerRow) + 1;
            var col = (i % seatsPerRow) + 1;
            var seatType = (col == 1 || col == seatsPerRow) ? SeatType.Window : SeatType.Aisle;

            seats.Add(new Seat
            {
                CarriageId = carriageId,
                SeatNumber = startingSeatNumber + i,
                RowNumber = row,
                ColumnNumber = col,
                SeatType = seatType,
                IsActive = true
            });
        }

        return seats;
    }

    /// <summary>
    /// Renumbers all seats sequentially across carriages ordered by CarriageNumber ascending.
    /// </summary>
    public static void RenumberTrainSeatsGlobally(IEnumerable<TrainCarriage> carriages)
    {
        var globalSeatNumber = 1;
        foreach (var carriage in carriages.OrderBy(c => c.CarriageNumber))
        {
            foreach (var seat in carriage.Seats.OrderBy(s => s.RowNumber).ThenBy(s => s.ColumnNumber))
            {
                seat.SeatNumber = globalSeatNumber++;
            }
        }
    }
}
