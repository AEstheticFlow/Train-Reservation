using System.ComponentModel.DataAnnotations;
using RailOpt.Analysis.Sorting;
using RailOpt.Application.DTOs;
using RailOpt.Domain.Entities;
using RailOpt.Domain.Enums;

namespace RailOpt.Web.ViewModels;

public class SearchTripsViewModel
{
    [Required]
    [Display(Name = "From Station")]
    public int SourceStationId { get; set; }

    [Required]
    [Display(Name = "To Station")]
    public int DestinationStationId { get; set; }

    [Required, DataType(DataType.Date)]
    [Display(Name = "Travel Date")]
    public DateTime TravelDate { get; set; } = DateTime.Today.AddDays(1);

    [Required, Range(1, 20)]
    [Display(Name = "Passengers")]
    public int SeatCount { get; set; } = 1;

    [Display(Name = "Sorting Algorithm")]
    public SortingAlgorithmType SortAlgorithm { get; set; } = SortingAlgorithmType.MergeSort;

    [Display(Name = "Sort By")]
    public SortCriterion SortCriterion { get; set; } = SortCriterion.EarliestDeparture;

    [Display(Name = "Include 1-Transfer Connections")]
    public bool IncludeTransfers { get; set; } = true;

    public List<Station> Stations { get; set; } = new();
    public List<TripSearchResultDto>? Results { get; set; }
    public List<TransferJourneyResultDto>? TransferResults { get; set; }
    public double? SortElapsedMs { get; set; }
    public string? AppliedAlgorithmName { get; set; }
    public int ActiveRoutesCount { get; set; }
    public int UpcomingTripsCount { get; set; }
}

public class CheckoutPaymentInputModel
{
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.SimulatedStripe;
    public string? CardHolderName { get; set; }
    public string? CardNumber { get; set; }
    public string? Expiry { get; set; }
    public string? Cvv { get; set; }
    public string? WalletPhone { get; set; }
}

public class CustomerDashboardViewModel
{
    public List<Booking> UpcomingBookings { get; set; } = new();
    public List<Booking> PreviousBookings { get; set; } = new();
    public List<Booking> CancelledBookings { get; set; } = new();
    public List<NotificationLog> Notifications { get; set; } = new();
    public decimal TotalConfirmedSpend { get; set; }
    public decimal TotalRefunded { get; set; }
}

public class ModifyBookingViewModel
{
    public int BookingId { get; set; }
    public string BookingReference { get; set; } = string.Empty;
    public string TrainLabel { get; set; } = string.Empty;
    public string RouteLabel { get; set; } = string.Empty;
    public int CurrentSeats { get; set; }
    [Required, Range(1, 20)]
    [Display(Name = "New Number of Seats")]
    public int NewSeatCount { get; set; }
    public decimal CurrentTotalPrice { get; set; }
}
