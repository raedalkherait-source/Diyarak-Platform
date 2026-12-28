using System.Globalization;
using System.Text.Json;
using Diyarak.Market.Listing;

namespace Diyarak.Api.Market;

internal static class MarketListingUpdateRequestParser
{
    internal static bool TryParse(
        JsonElement request,
        out UpdateListingPatch patch)
    {
        patch = default!;

        if (request.ValueKind != JsonValueKind.Object ||
            !request.TryGetProperty("version", out JsonElement versionElement) ||
            versionElement.ValueKind != JsonValueKind.Number ||
            !versionElement.TryGetInt64(out long version) ||
            version <= 0)
        {
            return false;
        }

        bool updateContext = request.TryGetProperty(
            "context",
            out JsonElement contextElement);
        bool updateHeadline = request.TryGetProperty(
            "headline",
            out JsonElement headlineElement);
        bool updatePrice = request.TryGetProperty(
            "price",
            out JsonElement priceElement);
        bool updateAvailableFromDate = request.TryGetProperty(
            "availableFromDate",
            out JsonElement availableFromDateElement);
        bool updateContact = request.TryGetProperty(
            "contact",
            out JsonElement contactElement);

        bool updateDescription = request.TryGetProperty(
            "description",
            out JsonElement descriptionElement);

        ListingContext? context = null;
        ListingDescription? description = null;
        ListingHeadline? headline = null;
        ListingPrice? price = null;
        ListingAvailableFromDate? availableFromDate = null;
        ListingContactOptions? contact = null;

        if (updateContact &&
            !TryParseContact(contactElement, out contact))
        {
            return false;
        }

        if (updateContext &&
            !TryParseContext(contextElement, out context))
        {
            return false;
        }

        if (updateHeadline &&
            !TryParseHeadline(headlineElement, out headline))
        {
            return false;
        }

        if (updateDescription &&
            !TryParseDescription(descriptionElement, out description))
        {
            return false;
        }

        if (updatePrice &&
            !TryParsePrice(priceElement, out price))
        {
            return false;
        }

        if (updateAvailableFromDate &&
            !TryParseAvailableFromDate(
                availableFromDateElement,
                out availableFromDate))
        {
            return false;
        }

        patch = new UpdateListingPatch(
            version,
            updateContext,
            context,
            updateHeadline,
            headline,
            updatePrice,
            price,
            updateAvailableFromDate,
            availableFromDate,
            updateContact,
            contact,
            updateDescription,
            description);

        return true;
    }

    private static bool TryParseContext(
        JsonElement element,
        out ListingContext? context)
    {
        context = null;

        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(
                "publishingRole",
                out JsonElement publishingRoleElement) ||
            publishingRoleElement.ValueKind != JsonValueKind.String ||
            !Enum.TryParse(
                publishingRoleElement.GetString(),
                ignoreCase: true,
                out PublishingRole publishingRole) ||
            !Enum.IsDefined(publishingRole) ||
            !element.TryGetProperty(
                "transactionIntent",
                out JsonElement transactionIntentElement) ||
            transactionIntentElement.ValueKind != JsonValueKind.String ||
            !Enum.TryParse(
                transactionIntentElement.GetString(),
                ignoreCase: true,
                out TransactionIntent transactionIntent) ||
            !Enum.IsDefined(transactionIntent))
        {
            return false;
        }

        context = new ListingContext(
            publishingRole,
            transactionIntent);

        return true;
    }

    private static bool TryParseHeadline(
        JsonElement element,
        out ListingHeadline? headline)
    {
        headline = null;

        if (element.ValueKind != JsonValueKind.String)
            return false;

        string? value = element.GetString();

        if (string.IsNullOrWhiteSpace(value))
            return false;

        headline = new ListingHeadline(value);
        return true;
    }

    /// <summary>Nothing, or only spaces, removes the description.</summary>
    private static bool TryParseDescription(
        JsonElement element,
        out ListingDescription? description)
    {
        description = null;

        if (element.ValueKind == JsonValueKind.Null)
            return true;

        if (element.ValueKind != JsonValueKind.String)
            return false;

        string text = ListingDescription.Tidy(element.GetString()!);
        if (text.Length == 0)
            return true;

        if (text.Length > ListingDescription.MaximumLength)
            return false;

        description = new ListingDescription(text);
        return true;
    }

    private static bool TryParsePrice(
        JsonElement element,
        out ListingPrice? price)
    {
        price = null;

        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty(
                "isOnRequest",
                out JsonElement isOnRequestElement) ||
            (isOnRequestElement.ValueKind != JsonValueKind.True &&
             isOnRequestElement.ValueKind != JsonValueKind.False))
        {
            return false;
        }

        bool isOnRequest = isOnRequestElement.GetBoolean();
        bool hasAmount = element.TryGetProperty(
            "amount",
            out JsonElement amountElement);
        bool hasCurrency = element.TryGetProperty(
            "currency",
            out JsonElement currencyElement);

        RentPeriod? rentPeriod = null;
        if (element.TryGetProperty("rentPeriod", out JsonElement periodElement) && periodElement.ValueKind != JsonValueKind.Null)
        {
            rentPeriod = periodElement.ValueKind != JsonValueKind.String ? null : periodElement.GetString() switch
            {
                nameof(RentPeriod.Month) => RentPeriod.Month,
                nameof(RentPeriod.Year) => RentPeriod.Year,
                nameof(RentPeriod.Day) => RentPeriod.Day,
                _ => null,
            };

            if (rentPeriod is null)
                return false;
        }

        bool isNegotiable = false;
        if (element.TryGetProperty("isNegotiable", out JsonElement negotiableElement))
        {
            if (negotiableElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return false;

            isNegotiable = negotiableElement.GetBoolean();
        }

        if (isOnRequest)
        {
            if (hasAmount || hasCurrency || rentPeriod is not null || isNegotiable)
                return false;

            price = ListingPrice.OnRequest();
            return true;
        }

        if (!hasAmount ||
            amountElement.ValueKind != JsonValueKind.Number ||
            !amountElement.TryGetDecimal(out decimal amount) ||
            amount < 0m ||
            !hasCurrency ||
            currencyElement.ValueKind != JsonValueKind.String ||
            !Currency.TryCreate(
                currencyElement.GetString(),
                out Currency? currency))
        {
            return false;
        }

        price = ListingPrice.Known(
            new Money(amount, currency),
            rentPeriod,
            isNegotiable);

        return true;
    }

    private static bool TryParseAvailableFromDate(
        JsonElement element,
        out ListingAvailableFromDate? availableFromDate)
    {
        availableFromDate = null;

        if (element.ValueKind == JsonValueKind.Null)
            return true;

        if (element.ValueKind != JsonValueKind.String ||
            !DateOnly.TryParseExact(
                element.GetString(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateOnly date))
        {
            return false;
        }

        availableFromDate = new ListingAvailableFromDate(date);
        return true;
    }

    /// <summary>
    /// <c>null</c> clears the contact options; otherwise both booleans are required and at least
    /// one channel must be allowed.
    /// </summary>
    private static bool TryParseContact(
        JsonElement element,
        out ListingContactOptions? contact)
    {
        contact = null;

        if (element.ValueKind == JsonValueKind.Null)
            return true;

        if (element.ValueKind != JsonValueKind.Object ||
            !element.TryGetProperty("allowCalls", out JsonElement callsElement) ||
            !element.TryGetProperty("allowWhatsApp", out JsonElement whatsAppElement) ||
            callsElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
            whatsAppElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return false;
        }

        bool allowCalls = callsElement.GetBoolean();
        bool allowWhatsApp = whatsAppElement.GetBoolean();

        if (!allowCalls && !allowWhatsApp)
            return false;

        contact = new ListingContactOptions(allowCalls, allowWhatsApp);
        return true;
    }
}
