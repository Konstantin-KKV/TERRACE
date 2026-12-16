using System.Linq;
using Terrace.Core;
using Terrace.Simulation;

public partial class MainScene
{
    private void StudyRelations(ref StudyCue cue)
    {
        var observer = GetSelectedOrganization().Id;
        // Keep the focus on the observer who actually paid, including after a group switch.
        var receipt = _world.History.FirstOrDefault(e => e.Type == "InquiryMade" && e.RestrictedTo is { Count: 1 });
        if (receipt != null) observer = receipt.RestrictedTo.Single();
        var claim = receipt == null ? null : _world.KnowledgeClaims.FirstOrDefault(c =>
            c.ObserverId == observer && receipt.RelatedEntityIds.Contains(c.Id.Value) && c.Evidence.Count > 0);
        var debit = receipt == null ? null : _world.Transactions.FirstOrDefault(t =>
            receipt.RelatedEntityIds.Contains(t.Id) && t.Amount == -RelationshipIcebergPolicy.InquiryCost);
        var reading = _reading == _relationshipDesk && _reading != null;
        var map = StudyVisible("relationship-network-chart");
        var quote = StudyVisible("relationship-inquiry") && reading;
        if (receipt != null && observer != _world.SelectedOrganizationId)
        {
            cue = new(BiographyText("Return to the observer's group", "Вернитесь в группу, которая запрашивала сведения") +
                " · " + _world.Organizations[observer].Name, false);
            return;
        }
        cue = _studyStep switch
        {
            0 => new(BiographyText("Open Relationships. The iceberg shows only the connections your group knows about.",
                "Откройте «Отношения». На айсберге видны только связи, известные вашей группе."),map || reading),
            1 => new(BiographyText("Choose Inquiries on the map. Read the fee and the balance before spending.",
                "На карте выберите «Справки». Сверьте цену и остаток до оплаты."),quote || claim != null),
            2 => new(quote ? BiographyText("Make a private inquiry for 30. A single account is still unconfirmed.",
                "Наведите справки за 30. У сообщения один источник, сведения пока не подтверждены.") :
                BiographyText("Return to Relationships and open Inquiries.","Вернитесь в «Отношения» и откройте «Справки»."),
                claim != null && debit != null),
            _ => new(reading ? BiographyText("Close the file with Esc. Open Sources on the iceberg and check the date of the account.",
                "Закройте досье клавишей Esc. На айсберге откройте «Источники» и найдите дату сообщения.") :
                BiographyText("In Relationships open Sources on the iceberg and check the date of the account.",
                "Откройте «Отношения». На айсберге выберите «Источники» и проверьте дату сообщения."),
                reading && _readingKey == "chronicle" && claim != null && debit != null
                    && _selectedClaimId == claim.Id, true)
        };
    }
}
