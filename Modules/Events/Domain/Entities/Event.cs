using System.Security.Cryptography;
using System.Text;
using BuildingBlocks.Domain;
using Modules.Events.Domain.Enums;
using Modules.Events.Domain.Events;

namespace Modules.Events.Domain.Entities;

public class Event : AggregateRoot<Guid>
{
    private const double MaxCheckInDistanceKm = 2.0;

    public Guid OrganizerId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public DateTime EventDate { get; private set; }
    public string LocationUrl { get; private set; } = string.Empty;
    public string? LocationName { get; private set; }
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public int? CityId { get; private set; }
    public int? InterestId { get; private set; }
    public int? Capacity { get; private set; }
    public bool IsPaid { get; private set; }
    public decimal? Price { get; private set; }
    public string? GroupChatUrl { get; private set; }
    public string? ExtraNotes { get; private set; }
    public string? CheckInCode { get; private set; }
    public EventStatus Status { get; private set; } = EventStatus.Published;
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private readonly List<EventRule> _rules = new();
    public IReadOnlyCollection<EventRule> Rules => _rules.AsReadOnly();

    private readonly List<EventParticipant> _participants = new();
    public IReadOnlyCollection<EventParticipant> Participants => _participants.AsReadOnly();

    private readonly List<EventWaitlistEntry> _waitlistEntries = new();
    public IReadOnlyCollection<EventWaitlistEntry> WaitlistEntries => _waitlistEntries.AsReadOnly();

    private readonly List<EventComment> _comments = new();
    public IReadOnlyCollection<EventComment> Comments => _comments.AsReadOnly();

    private readonly List<EventReview> _reviews = new();
    public IReadOnlyCollection<EventReview> Reviews => _reviews.AsReadOnly();

    private Event() { }

    public static Event Create(
        Guid organizerId,
        string title,
        DateTime eventDate,
        string locationUrl,
        string? locationName = null,
        int? cityId = null,
        int? interestId = null,
        int? capacity = null,
        bool isPaid = false,
        decimal? price = null,
        string? groupChatUrl = null,
        string? extraNotes = null,
        double? latitude = null,
        double? longitude = null)
    {
        var ev = new Event
        {
            Id = Guid.NewGuid(),
            OrganizerId = organizerId,
            Title = title.Trim(),
            EventDate = eventDate,
            LocationUrl = locationUrl.Trim(),
            LocationName = locationName?.Trim(),
            Latitude = latitude,
            Longitude = longitude,
            CityId = cityId,
            InterestId = interestId,
            Capacity = capacity,
            IsPaid = isPaid,
            Price = isPaid ? price : null,
            GroupChatUrl = groupChatUrl?.Trim(),
            ExtraNotes = extraNotes?.Trim(),
            Status = EventStatus.Published,
            CreatedAt = DateTime.UtcNow
        };

        ev.AddDomainEvent(new EventCreatedDomainEvent(ev.Id, ev.OrganizerId, ev.Title, ev.EventDate));
        return ev;
    }

    public void UpdateDetails(
        string title,
        DateTime eventDate,
        string locationUrl,
        string? locationName,
        int? cityId,
        int? interestId,
        int? capacity,
        bool isPaid,
        decimal? price,
        string? groupChatUrl,
        string? extraNotes,
        double? latitude = null,
        double? longitude = null)
    {
        if (Status != EventStatus.Published)
            throw new InvalidOperationException("Yalnızca yayında olan etkinlikler güncellenebilir.");

        if (capacity.HasValue && capacity.Value < _participants.Count)
            throw new InvalidOperationException($"Kontenjan mevcut katılımcı sayısından ({_participants.Count}) az olamaz.");

        Title = title.Trim();
        EventDate = eventDate;
        LocationUrl = locationUrl.Trim();
        LocationName = locationName?.Trim();
        Latitude = latitude;
        Longitude = longitude;
        CityId = cityId;
        InterestId = interestId;
        Capacity = capacity;
        IsPaid = isPaid;
        Price = isPaid ? price : null;
        GroupChatUrl = groupChatUrl?.Trim();
        ExtraNotes = extraNotes?.Trim();
        UpdatedAt = DateTime.UtcNow;
    }

    public void ClearRules() => _rules.Clear();

    public void AddRule(string ruleText, bool isCustom = false)
    {
        if (string.IsNullOrWhiteSpace(ruleText)) return;
        var order = _rules.Count + 1;
        _rules.Add(new EventRule(Id, ruleText, isCustom, order));
    }

    public void AddParticipant(Guid userId)
    {
        if (Status != EventStatus.Published)
            throw new InvalidOperationException("Yalnızca yayında olan etkinliklere katılım sağlanabilir.");

        if (Capacity.HasValue && _participants.Count >= Capacity.Value)
            throw new InvalidOperationException("Etkinlik kontenjanı dolmuştur.");

        if (_participants.Any(p => p.UserId == userId))
            throw new InvalidOperationException("Bu etkinliğe zaten katıldınız.");

        var waitlistEntry = _waitlistEntries.FirstOrDefault(w => w.UserId == userId);
        if (waitlistEntry is not null)
            _waitlistEntries.Remove(waitlistEntry);

        _participants.Add(new EventParticipant(Id, userId));
    }

    public void RemoveParticipant(Guid userId)
    {
        var participant = _participants.FirstOrDefault(p => p.UserId == userId);
        if (participant != null)
        {
            _participants.Remove(participant);
        }
    }

    public Guid? RemoveParticipantAndPromoteNext(Guid userId)
    {
        var participant = _participants.FirstOrDefault(p => p.UserId == userId);
        if (participant is null)
            return null;

        _participants.Remove(participant);

        if (Status != EventStatus.Published)
            return null;

        if (Capacity.HasValue && _participants.Count >= Capacity.Value)
            return null;

        var nextInLine = _waitlistEntries
            .OrderBy(w => w.JoinedAt)
            .FirstOrDefault();

        if (nextInLine is null)
            return null;

        _waitlistEntries.Remove(nextInLine);
        _participants.Add(new EventParticipant(Id, nextInLine.UserId));
        return nextInLine.UserId;
    }

    public EventWaitlistEntry AddToWaitlist(Guid userId)
    {
        if (Status != EventStatus.Published)
            throw new InvalidOperationException("Yalnızca yayında olan etkinliklerin yedek listesine girilebilir.");

        if (!Capacity.HasValue || _participants.Count < Capacity.Value)
            throw new InvalidOperationException("Etkinlikte boş kontenjan varken doğrudan katılım sağlayabilirsiniz.");

        if (_participants.Any(p => p.UserId == userId))
            throw new InvalidOperationException("Bu etkinliğe zaten katıldınız.");

        if (_waitlistEntries.Any(w => w.UserId == userId))
            throw new InvalidOperationException("Zaten yedek listedesiniz.");

        var entry = new EventWaitlistEntry(Id, userId);
        _waitlistEntries.Add(entry);
        return entry;
    }

    public bool RemoveFromWaitlist(Guid userId)
    {
        var entry = _waitlistEntries.FirstOrDefault(w => w.UserId == userId);
        if (entry is null)
            return false;

        _waitlistEntries.Remove(entry);
        return true;
    }

    public EventComment AddComment(Guid userId, string content, Guid? parentCommentId = null)
    {
        if (Status == EventStatus.Cancelled)
            throw new InvalidOperationException("İptal edilen etkinliğe yorum yazılamaz.");

        if (parentCommentId.HasValue)
        {
            var parentExists = _comments.Any(c => c.Id == parentCommentId.Value && !c.IsDeleted);
            if (!parentExists)
                throw new InvalidOperationException("Yanıt verilmek istenen yorum bulunamadı.");
        }

        var comment = new EventComment(Id, userId, content, parentCommentId);
        _comments.Add(comment);
        return comment;
    }

    public EventReview AddReview(Guid userId, int rating, string? comment = null)
    {
        if (Status == EventStatus.Cancelled)
            throw new InvalidOperationException("İptal edilen etkinlik değerlendirilemez.");

        if (OrganizerId == userId)
            throw new InvalidOperationException("Kendi etkinliğinizi değerlendiremezsiniz.");

        if (Status != EventStatus.Completed && EventDate > DateTime.UtcNow)
            throw new InvalidOperationException("Etkinlik başlamadan değerlendirme yapılamaz.");

        if (_participants.All(p => p.UserId != userId))
            throw new InvalidOperationException("Yalnızca etkinliğe katılan kullanıcılar değerlendirme yapabilir.");

        if (_reviews.Any(r => r.UserId == userId))
            throw new InvalidOperationException("Bu etkinliği zaten değerlendirdiniz.");

        var review = new EventReview(Id, userId, rating, comment);
        _reviews.Add(review);
        return review;
    }

    public string GenerateCheckInCode()
    {
        if (Status != EventStatus.Published)
            throw new InvalidOperationException("Yalnızca yayında olan etkinlikler için check-in kodu oluşturulabilir.");

        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        CheckInCode = RandomNumberGenerator.GetString(alphabet, 8);
        UpdatedAt = DateTime.UtcNow;
        return CheckInCode;
    }

    public EventParticipant CheckInParticipant(Guid userId, string checkInCode, double? latitude = null, double? longitude = null)
    {
        if (Status != EventStatus.Published)
            throw new InvalidOperationException("Yalnızca yayında olan etkinliklerde check-in yapılabilir.");

        if (string.IsNullOrWhiteSpace(CheckInCode) ||
            !string.Equals(CheckInCode, checkInCode.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Check-in kodu geçersiz.");
        }

        var participant = _participants.FirstOrDefault(p => p.UserId == userId);
        if (participant is null)
            throw new InvalidOperationException("Check-in yapabilmek için etkinliğe katılmış olmalısınız.");

        if (Latitude.HasValue && Longitude.HasValue && latitude.HasValue && longitude.HasValue)
        {
            var distanceKm = CalculateDistanceKm(Latitude.Value, Longitude.Value, latitude.Value, longitude.Value);
            if (distanceKm > MaxCheckInDistanceKm)
                throw new InvalidOperationException("Etkinlik konumuna yeterince yakın değilsiniz.");
        }

        participant.MarkCheckedIn(latitude, longitude);
        return participant;
    }

    public void Cancel(string reason)
    {
        Status = EventStatus.Cancelled;
        UpdatedAt = DateTime.UtcNow;
        AddDomainEvent(new EventCancelledDomainEvent(Id, reason));
    }

    private static double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadiusKm = 6371.0;
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return earthRadiusKm * c;
    }

    /// <summary>
    /// Ekrandaki WhatsApp formatında kopyalanabilir canlı duyuru metnini üretir.
    /// </summary>
    public string GenerateWhatsAppAnnouncement()
    {
        return BuildWhatsAppAnnouncement(
            Title,
            EventDate,
            LocationName,
            LocationUrl,
            Capacity,
            IsPaid,
            Price,
            _rules.OrderBy(r => r.DisplayOrder).Select(r => r.RuleText),
            ExtraNotes,
            GroupChatUrl
        );
    }

    /// <summary>
    /// Statik duyuru şablonu oluşturucu — henüz DB'ye kaydedilmemiş önizlemeler için de kullanılabilir.
    /// </summary>
    public static string BuildWhatsAppAnnouncement(
        string title,
        DateTime eventDate,
        string? locationName,
        string? locationUrl,
        int? capacity,
        bool isPaid,
        decimal? price,
        IEnumerable<string>? rules,
        string? extraNotes,
        string? groupChatUrl)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Değerli Katılımcılarımız;\n");
        sb.AppendLine($"🗓️ *{title}* etkinliğimiz *{eventDate:dd.MM.yyyy - HH:mm}* tarihinde gerçekleşecektir.\n");

        if (!string.IsNullOrWhiteSpace(locationName))
        {
            sb.AppendLine($"📍 *Mekan:* {locationName}");
        }

        if (!string.IsNullOrWhiteSpace(locationUrl))
        {
            sb.AppendLine($"📍 *Konum:* {locationUrl}");
        }

        if (capacity.HasValue && capacity > 0)
        {
            sb.AppendLine($"👥 *Kontenjan:* {capacity} Kişi");
        }

        if (isPaid && price.HasValue)
        {
            sb.AppendLine($"💳 *Ücret:* {price:N0} ₺");
        }

        var ruleList = rules?.Where(r => !string.IsNullOrWhiteSpace(r)).ToList();
        if (ruleList != null && ruleList.Any())
        {
            sb.AppendLine("\n⚠️ *Kurallar:*");
            foreach (var rule in ruleList)
            {
                sb.AppendLine($"• {rule.Trim()}");
            }
        }

        if (!string.IsNullOrWhiteSpace(extraNotes))
        {
            sb.AppendLine($"\n📝 *Not:* {extraNotes.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(groupChatUrl))
        {
            sb.AppendLine($"\n💬 *Etkinlik Grubu:* {groupChatUrl.Trim()}");
        }

        sb.AppendLine("\nKatılımlarınızı bekliyoruz! 🌿");
        return sb.ToString();
    }
}
