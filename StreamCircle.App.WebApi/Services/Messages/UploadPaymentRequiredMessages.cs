namespace StreamCircle.App.WebApi.Services.Messages;

internal static class UploadPaymentRequiredMessages
{
    internal static (string Title, string Detail) Build(string langCode) => langCode switch
    {
        "tr" => (
            Title:  "Yükleme henüz açık değil",
            Detail: "Bu etkinlik için ödeme henüz tamamlanmadığından fotoğraf ve video yükleyemezsiniz. Lütfen daha sonra tekrar deneyin."
        ),
        "nl" => (
            Title:  "Uploaden nog niet beschikbaar",
            Detail: "Voor dit evenement is de betaling nog niet voltooid, dus u kunt nog geen foto's of video's uploaden. Probeer het later opnieuw."
        ),
        _ => (
            Title:  "Uploads aren't open yet",
            Detail: "Payment for this event hasn't been completed yet, so photo and video uploads aren't available. Please try again later."
        )
    };
}
