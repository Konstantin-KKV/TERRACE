using System;
using System.Linq;
using Godot;
using Terrace.Core;

public partial class MainScene
{
    // A reference index, local to the active campaign window. Following a reference is
    // separate from opening its destination so reading cannot spend money or change roles.
    private sealed record Entry(string Id, int Section, Workspace? Page, string Picture,
        string Heading, string Text, string Example, string Related, string Keywords)
    {
        public int MatchScore(string query)
        {
            static string Fold(string value) => value.ToLowerInvariant().Replace('ё','е');
            if (string.IsNullOrWhiteSpace(query)) return 0;
            var terms = Fold(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var heading = Fold(Heading);
            var index = heading + " " + Fold(Keywords);
            var body = index + " " + Fold(Text + " " + Example);
            if (terms.All(word => heading.Contains(word))) return 3;
            if (terms.All(word => index.Contains(word))) return 2;
            return terms.All(word => body.Contains(word)) ? 1 : 0;
        }
    }

    private Entry[] HandbookEntries()
    {
        string T(string en, string ru) => BiographyText(en, ru);
        var home = PresentationSettingsDialog.WorkspaceKey(1);
        var back = home.Length == 0 ? string.Empty : T($"{home} returns to HQ. ", $"{home} возвращает в штаб. ");
        return new Entry[]
        {
            new("hq",1,Workspace.Overview,"01-basement",T("Around HQ","В штабе"),
                T("Start with the next fixture. The cashbook opens group payments. Once the group has a room, the meeting table leads to the council and the cabinet to the archive.",
                  "Сначала посмотрите, когда следующий матч. В кассе видны платежи группы. В арендованной комнате стол собраний ведёт в совет, а шкаф — в архив."),
                T("Use Tab to reach a room link and Space to follow it. " + back + "Hover over an unavailable action and press F1 to see its reason.",
                  "Нажимайте Tab, чтобы выбрать предмет, и пробел, чтобы открыть его. " + back + "Наведите мышь на недоступное действие и нажмите F1, чтобы узнать причину."),
                "council","headquarters room штаб доска объявлений комната"),
            new("council",1,Workspace.Group,"meeting-room",T("Council decisions","Решения совета"),
                T("Check who belongs to the group and what is waiting on the agenda. A proposal can fail. Read the decision before relying on the proposed policy.",
                  "Сверьте состав группы и вопросы на повестке. Предложение могут отклонить. Прежде чем рассчитывать на новый порядок, прочтите решение совета."),
                T("An approval and a payment leave different records. Check the minutes for the decision and the cashbook for an actual debit.",
                  "Одобрение и расход оставляют разные записи. Решение ищите в протоколе, списание со счёта проверяйте в кассе."),
                "funds","council agenda vote politics совет повестка голосование протокол"),
            new("funds",1,Workspace.Records,"01-basement",T("Group cashbook","Касса группы"),
                T("Use the dated ledger to trace money in and out. A proposed trip can compete with print costs. Check the balance left after each choice.",
                  "В книге кассы видны поступления и расходы по датам. Если потратиться на выезд, на печать может не хватить. Сравните остаток после каждого решения."),
                T("A forecast for the rest of the month can change. Find the dated transaction to confirm an expense already paid.",
                  "Прогноз до конца месяца ещё может измениться. Подтверждение уже оплаченного расхода ищите в записи с датой."),
                "travel","cashbook budget ledger payment finance money касса бюджет оплата деньги финансы"),
            new("career",1,null,"meeting-room",T("Your own week","Личная неделя"),
                T("Read the fixture alongside your own free time, health and money. A shift may pay for a ticket while leaving less time for group work.",
                  "Перед матчем сверьте свои свободные часы, здоровье и деньги. Смена поможет заработать на билет, но на дела группы останется меньше времени."),
                T("A group booking does not settle your personal plans. Check the journal after the match to see whether you went and with whom.",
                  "Даже если группа оформила бронь, у вас остаются личные планы. В дневнике после матча проверьте, поехали ли вы и с кем."),
                "travel","personal career time income health job семья карьера работа здоровье время дневник"),
            new("relations",1,Workspace.Relationships,"meeting-room",T("Reading the iceberg","Как читать айсберг"),
                T("Choose an organization and inspect the source and status of each claim. Two accounts of the same relationship can disagree.",
                  "Выберите организацию и проверьте источник и статус каждого сообщения. Свидетельства об одних и тех же отношениях могут расходиться."),
                T("An unconfirmed story about a merger is a lead. Check its status again before treating the groups as one.",
                  "Слух об объединении групп ещё предстоит проверить. Вернитесь к сообщению и уточните его статус, прежде чем считать группы единым целым."),
                "archive","relationships iceberg rumours alliance rivalry отношения айсберг союз слух"),
            new("draft",2,Workspace.Culture,"workshop-threshold",T("Draft and revision","Эскиз и версия"),
                T("Choose a sector, add visible artwork and give it a name. Save creates a revision for the group, free of charge. First banner lets you practise separately.",
                  "Выберите сектор, добавьте видимое изображение и дайте ему название. Сохранение создаёт версию для группы бесплатно. Потренироваться можно в разделе «Первый баннер»."),
                T("Move lettering with the arrows and resize with Shift + arrows. If version 1 is already on order, saving version 2 leaves that order intact.",
                  "Стрелки сдвигают надпись, Shift со стрелками меняет размер. Если версию 1 уже заказали, сохранение версии 2 не затронет заказ."),
                "quote","draft revision sketch workshop layer editor design эскиз черновик макет мастерская версия слой"),
            new("quote",2,Workspace.Culture,"print-workshop",T("Material quote","Смета материалов"),
                T("A quote estimates the cost of the current cut. Fix any errors and compare the required hands with the forecast crowd. Reading the estimate is free.",
                  "Смета показывает стоимость текущего раскроя. Исправьте ошибки и сравните, сколько рук нужно и сколько людей ожидается. Просмотр сметы бесплатный."),
                T("Change the size of the lettering and check the new cost before ordering. Expected attendance may still fall before kick-off.",
                  "Измените размер надписи и сверьте новую цену перед заказом. До начала матча часть участников ещё может отказаться."),
                "order","quote estimate price material cost смета расчёт цена стоимость материал"),
            new("order",2,Workspace.Matchday,"print-workshop",T("Order and payment","Заказ и оплата"),
                T("Choose a saved revision and an eligible fixture. Check the deadline, available funds and quoted amount. Confirming pays for that revision from the group account.",
                  "Выберите сохранённую версию и подходящий матч. Проверьте срок, остаток в кассе и сумму. При подтверждении группа оплачивает выбранную версию."),
                T("Look up the payment in the cashbook and the print lot under that fixture. Before cancelling, check the refund offered today.",
                  "Платёж ищите в кассе, партию материалов — в записи матча. Перед отменой проверьте, сколько вернут сегодня."),
                "stock","paid order debit refund booking оплаченный заказ платёж возврат отмена"),
            new("stock",2,Workspace.Matchday,"workshop-threshold",T("Material inventory","Учёт материалов"),
                T("Open the fixture with a paid display. The lot lists cells by material and the revision they belong to. Check whether they are reserved, used or retained.",
                  "Откройте матч с оплаченным перформансом. В партии указаны версия и число ячеек каждого материала. Проверьте, что в резерве, что израсходовано и что осталось на хранении."),
                T("A paid cut and a display in the stand can differ. Compare the paid cells with what the available supporters could actually hold.",
                  "Оплаченный раскрой и картина на трибуне могут отличаться. Сравните число оплаченных ячеек с тем, сколько болельщики смогли поднять."),
                "stand","inventory stock reserved lot custody склад запас учёт партия резерв хранение"),
            new("banner",2,Workspace.Culture,"workshop-threshold",T("Reusable banners","Баннеры группы"),
                T("Check the material, size and manufacturing price before making a banner. Select an active banner on the shelf to book it for a fixture.",
                  "Перед изготовлением проверьте материал, размер и цену. Выберите действующий баннер на полке, чтобы закрепить его за матчем."),
                T("Home and away use can cause different wear. Inspect condition and restoration cost before the next trip.",
                  "Дома и на выезде баннер изнашивается по-разному. Перед следующей поездкой проверьте состояние и цену ремонта."),
                "draft","banner restoration wear баннер растяжка износ ремонт"),
            new("travel",3,Workspace.Matchday,"01-basement",T("Away travel","Выезд с группой"),
                T("Pick an away fixture and compare the fare, seats and expected travellers. Check the booking deadline before spending group funds.",
                  "Выберите гостевой матч и сравните тарифы, число мест и прогноз явки. Проверьте срок брони, прежде чем тратить деньги группы."),
                T("If both offers fit the expected party, compare how much each leaves for the display. A seat alone does not guarantee attendance.",
                  "Если оба варианта вмещают всех желающих, сравните, сколько останется на перформанс. Наличие места ещё не гарантирует явку."),
                "funds","travel away train bus ticket выезд поезд автобус билет бронь"),
            new("stand",3,Workspace.Matchday,"gallery",T("The stand on matchday","Трибуна в день матча"),
                T("Compare available hands with the material plan. Ordering the artwork commits money. The stand preview still depends on the people expected to turn up.",
                  "Сравните число участников и план раскладки. При заказе деньги уже списаны. Предпросмотр трибуны всё ещё зависит от прогноза явки."),
                T("After the fixture, compare turnout and the recorded display with your plan. A replay uses the recorded result.",
                  "После матча сравните явку и показанный перформанс с планом. Повтор опирается на запись этого матча."),
                "order","stand stadium matchday choreography crowd стадион трибуна день матча хореография явка"),
            new("calendar",3,Workspace.World,"gallery",T("Dates and grounds","Даты и стадионы"),
                T("Find the host city and stadium before choosing transport. Distinguish the match date from the earlier deadline to place an order.",
                  "Уточните город и стадион, прежде чем выбирать транспорт. Сверьте дату матча и более ранний срок оформления заказа."),
                T("Before advancing a week, check whether you would cross the last day to book the next trip.",
                  "Перед переходом на неделю вперёд проверьте, не пропустите ли вы последний день бронирования."),
                "travel","world map stadium calendar deadline мир карта стадион календарь срок"),
            new("archive",3,Workspace.Records,"gallery",T("Search the archive","Поиск в архиве"),
                T("Use the date, subject or search field to locate an earlier event. Read the entry alongside the original fixture or transaction.",
                  "Найдите событие по дате, теме или через строку поиска. Сопоставьте запись с исходным матчем или операцией в кассе."),
                T("An empty result can mean a filter is still active. Clear the query and broaden the date range before looking again.",
                  "Пустая выдача бывает следствием активного фильтра. Очистите запрос и расширьте период поиска."),
                "museum","archive history search ledger архив поиск история"),
            new("museum",3,Workspace.Museum,"gallery",T("Match keepsakes","Память о матчах"),
                T("Open the album to compare past visits. Look for the ground and the first visit stamp as well as the score.",
                  "Откройте альбом, чтобы сравнить прошлые поездки. Кроме счёта, обратите внимание на стадион и отметку о первом посещении."),
                T("An away-only filter hides home fixtures. Return to the full album to check the first home match.",
                  "Фильтр выездов скрывает домашние матчи. Вернитесь ко всему альбому, чтобы найти первую домашнюю игру."),
                "archive","museum album ticket passport stamp музей альбом билет паспорт штамп"),
            new("refund",3,null,"01-basement",T("Personal ticket refunds","Возврат личного билета"),
                T("Open the paid trip and check how much you will get back. Before setting out, returning either ticket of a paired trip cancels both. You cannot book the same fixture again.",
                  "Откройте оплаченную поездку и сверьте сумму возврата. До отправления сдача любого билета парной поездки отменит оба. Повторно купить билет на тот же матч нельзя."),
                T("After the first visit you can give up the second admission. Keep time for the journey home. Only dates fully released in advance allow a local shift or a family day.",
                  "После первого матча можно сдать второй билет. Оставьте время на дорогу домой. Смена или день с семьёй доступны, только если вы заранее освободили весь день."),
                "guest","refund cancellation missed departure возврат отмена удержание опоздание"),
            new("guest",3,Workspace.Matchday,"gallery",T("Places in the away end","Гостевая квота"),
                T("Read the guest allocation separately from the travel booking. One ticket can be held for an independent buyer. A cancellation or the end of that hold can move the group queue forward.",
                  "Сверьте квоту сектора с бронью транспорта. Один билет могут придержать для самостоятельной покупки. Возврат или окончание резерва продвигают очередь группы."),
                T("Eight coach seats and two admissions put six people on the waiting list. A diary stamp needs an actual visit. Find a shared match through the private meeting entry.",
                  "Если в автобусе восемь мест, а билетов два, в очереди останутся шестеро. Штамп в паспорте появится после посещения. Из записи о знакомстве можно открыть общий матч."),
                "rehearsal","allocation queue guest visitors очередь квота гости сектор"),
            new("rehearsal",2,Workspace.Culture,"print-workshop",T("Away rehearsal","Примерка на выезде"),
                T("Open the draft and select an away ground. Check fare, admissions and the crew. Remove a holder to test uncovered areas. A rehearsal does not buy tickets or order materials.",
                  "В эскизе выберите гостевой стадион. Сверьте проезд, билеты и состав. Уберите одного держателя и посмотрите, где остались пропуски. Примерка бесплатна."),
                T("Review a smaller print and apply it to the draft. Undo restores the whole cut. Save the new version separately. Paid production currently covers home games.",
                  "Сравните меньший вариант и примените его к эскизу. Отмена вернёт весь раскрой. Сохраните новую версию отдельно. Заказать печать пока можно к домашнему матчу."),
                "draft","rehearsal holder gaps preview примерка держатель пропуски репетиция"),
            new("identity",1,null,"meeting-room",T("My views and privacy","Моя позиция и приватность"),
                T("In Profile, save your own account of your ties to places and cultures. You decide which lines other members can see. A birthplace or a surname never sets your vote.",
                    "В профиле укажите близкие места и культуры. Вы сами решаете, какие сведения увидят другие участники. Место рождения и фамилия не определяют ваш голос."),
                T("A private view stays out of the register. Choose If asked to answer a consultation. The minutes keep what was actually said.",
                    "Личная позиция скрыта. Если выбрано «Если спросят», участник может ответить на вопрос совета. Уже сказанное останется в протоколе."),
                "byline","privacy view affiliation belief citizenship профиль мнение позиция гражданство"),
            new("byline",1,null,"meeting-room",T("Nickname and byline","Прозвище и подпись"),
                T("Your first stamp, away visit, printed report or keepsake can suggest a nickname. Choose it or type your own. Only public signatures appear on new drafts.",
                    "После первой отметки, выезда, публикации или памятной записи можно взять предложенное прозвище или вписать своё. Новые тексты получают только открытую подпись."),
                T("A draft keeps its byline through publication and correction. Clear the nickname to sign future reports with your name.",
                    "Подпись черновика сохраняется при публикации и правке. Очистите прозвище, чтобы подписывать новые тексты своим именем."),
                "identity","credit alias byline подпись автор псевдоним"),
            new("court",1,null,"meeting-room",T("Sport and the local cup","Спорт и городской кубок"),
                T("Check available places, free time and the cost in Sport. A reservation is separate from attendance. A finished class takes your own time and money.",
                    "В разделе «Спорт» сверьте места, время и стоимость. Запись ещё не означает участие. Занятие требует личного времени и денег."),
                T("Football and fitness train different abilities. The cup checks your experience, team and schedule again before play. Sports results confer no council powers.",
                    "Футбол и общая подготовка развивают разные качества. Перед игрой снова проверяются опыт, состав и расписание. Кубок не даёт прав в совете."),
                "career","fitness football coaching тренировка занятие футбол спорт"),
            new("reply",3,Workspace.Records,"gallery",T("Signing for a group","Ответ от имени группы"),
                T("In the paper, review the actual shortfall. Only the current authorized leader can answer. A personal report gives no signing rights.",
                    "В газете сверьте замечание с итогами события. Ответить может только действующий руководитель с правом подписи. Личная публикация таких прав не даёт."),
                T("Cite an earlier completed project if available. The readership counts deliveries to witnesses. It cannot grant membership or turn a partial result into a success.",
                    "Если есть подходящее завершённое дело, сошлитесь на него. Охват учитывает доставку свидетелям. Он не меняет состав группы и итог показа."),
                "archive","reply witnesses criticism ответ опровержение критика газета"),
            new("paired",2,Workspace.Culture,"print-workshop",T("Two home sectors","Два домашних сектора"),
                T("Pay for the first solo print. Check the second sector, artwork revision, angle, copies, date and remaining balance before confirming a separate order.",
                    "Оплатите первый одиночный показ. Перед отдельным заказом сверьте второй сектор, версию эскиза, угол, тираж, дату и остаток денег."),
                T("The first print needs its minimum crew. Only free holders can raise extra copies. Check crosses for omissions and both receipts in the match archive.",
                    "Первому показу нужен минимальный состав. Дополнительные копии поднимут свободные держатели. В архиве матча проверьте пропуски на схеме и оба чека."),
                "stock","paired second sector rotation два сектора поворот экземпляры"),
            new("practice",1,null,"meeting-room",T("Learning from a teammate","Занятие с товарищем"),
                T("Look inside the group yearbook for three working days spanning at least a year. A teammate with the skill can teach you after two shared projects on different days, a meeting and mutual trust.",
                  "В ежегоднике группы найдите три дня работы за год или дольше. Для занятия нужны два дня общих дел, знакомство и взаимное доверие. Наставник должен владеть навыком."),
                T("Keep two hours free and check your personal review at least a week after meeting. Both of you must be active in the same group and town. You can learn from this teacher once.",
                  "Через неделю после встречи проверьте личные итоги и оставьте два часа. Оба участника должны действовать в одной группе и городе. У каждого можно научиться один раз."),
                "career","teammate lesson learning trust занятие наставник обучение доверие"),
            new("projects",2,Workspace.Culture,"workshop-threshold",T("Save as and restore","Сохранить как и восстановить"),
                T("Open Projects in the workshop. Save a separate design or duplicate a chosen revision before changing it. File a finished project to clear space in the working list.",
                  "В мастерской откройте «Проекты». Перед правками сохраните отдельную работу или скопируйте выбранную версию. Готовую работу можно убрать из рабочего списка."),
                T("Bring a filed project back from the register. A paid order keeps its approved revision even when you change the drawing.",
                  "Верните проект через опись. Оплаченный заказ сохранит утверждённую версию, даже если вы измените рисунок."),
                "goods","save as duplicate restore projects копия проекты восстановить"),
            new("goods",2,Workspace.Culture,"print-workshop",T("Patches, scarves and match cards","Нашивки, шарфы и открытки"),
                T("Choose a saved design. Check the dimensions, credit and total for the whole run before confirming. A match card needs a played fixture and a cover needs an issued fanzine.",
                  "Выберите сохранённый рисунок. Проверьте размер, авторство и цену всего тиража. Для открытки нужен сыгранный матч, для обложки — вышедший фанзин."),
                T("Stop an unfinished run to keep delivered copies and recover the unused portion. A member can later buy a copy with personal money. The maker stays on the label.",
                  "При остановке заказа готовые экземпляры останутся у группы. Вернётся только сумма за невыпущенную часть. Участник может купить экземпляр за свои деньги. Имя автора сохранится."),
                "projects","workshop goods patch postcard merchandise тираж нашивка атрибутика открытка"),
            new("artist",2,null,"print-workshop",T("A commission for an artist","Заказ художнику"),
                T("Check the personal journal for a group looking for a design for a home match. Read the brief and deadline before accepting. A supporter can draw for a group without joining it.",
                  "Проверьте в личном журнале заказы к домашнему матчу. Сверьте требования и срок. Можно работать для группы без вступления в неё."),
                T("If the reviewer asks for a change, allow another hour. Acceptance pays the credited artists. A matchday display appears in the portfolio only after it happens.",
                  "На правку после отзыва нужен ещё час. Авторы получат деньги после приёмки. Показ появится в портфолио только после матча, на котором работу действительно развернули."),
                "projects","artist commission feedback portfolio художник заказ портфолио соавтор"),
            new("publication",1,null,"print-workshop",T("My fanzine and print shop","Мой фанзин и печатня"),
                T("In the personal press desk, share a signed report and choose a product the next day. Photo prints require a shared picture. Compare the sales estimate with the copies needed to cover costs. Check the delivery date before setting a price.",
                  "В личной прессе поделитесь своим репортажем и на следующий день выберите товар. Для фотостудии нужен пост со снимком. Сравните прогноз продаж с тиражом для окупаемости. Проверьте срок доставки и выберите цену."),
                T("A station kiosk attracts more buyers but charges rent per run. Keep the same line and site to reuse equipment. You bear losses and keep the takings.",
                  "У вокзала больше покупателей, но за каждый тираж берут аренду. Сохраните место и вид товара, чтобы не покупать инструмент заново. Прибыль и убытки остаются у вас."),
                "byline","independent print supplier sales zine shop sticker photo business киоск стикеры фотостудия бизнес цены продажи типография уценка выручка"),
            new("charity",1,null,"gallery",T("Ticket stubs and charity","Билеты и благотворительность"),
                T("After a paid personal visit, open the used ticket in your passport. You may keep it, give it to an eligible group museum or offer it to collectors to fund local court places.",
                  "После платного личного посещения откройте корешок в паспорте. Его можно оставить, подарить музею своей группы или выставить на торги в пользу местной спортивной площадки."),
                T("A high reserve may attract no buyer. When it sells, the proceeds stay in the court fund. The visit stamp remains yours. A transferred stub cannot be sold again.",
                  "При высокой начальной цене покупателя может не найтись. Выручка останется в фонде площадки, а отметка о матче — в паспорте. Переданный билет нельзя продать повторно."),
                "collection","auction ticket donation charity корешок торги аукцион пожертвование"),
            new("collection",3,Workspace.Museum,"gallery",T("The museum wishlist","Список желаний музея"),
                T("In the group register choose a coming club fixture within six weeks. Keep up to three requests open. Only a donated ticket for that exact match and group can fill the request.",
                  "В описи группы выберите матч своего клуба в ближайшие шесть недель. Можно открыть три заявки. Для выполнения нужен подарок именно этой группе с указанного матча."),
                T("The request expires fourteen days after the game. Search the register for the object. Move it out of the HQ case before including it in an exhibition.",
                  "Через четырнадцать дней после матча срок заявки выйдет. Найдите предмет в описи. Перед выставкой заберите его из витрины штаба."),
                "charity","wishlist display case exhibition register витрина заявка опись выставка"),
            new("review",3,Workspace.World,"gallery",T("Relegation and a new owner","Вылет и смена владельца"),
                T("In a regional league a second relegation can bring a new owner. Open club rules in World and Calendar. The club notice and the association ruling have separate dates.",
                  "В региональной лиге повторный вылет может привести к продаже клуба. Откройте «Правила клуба» в разделе «Мир и календарь». У передачи клуба и решения ассоциации разные даты."),
                T("Check the affected ground before paying for registrations. When a paid trip falls short because of entry rules, look for the attendance report during the consultation.",
                  "Перед оплатой пропусков проверьте стадион. Если на оплаченный матч кого-то не пустили из-за правил входа, во время обсуждения поищите ведомость посещения."),
                "calendar","takeover relegation hearing access слушания смена владельца вылет регламент"),
            new("portrait",1,null,"meeting-room",T("Changing a portrait","Смена портрета"),
                T("A regional founder can have a local illustration in the personal profile. With the optional library, choose an unused alternative or restore the original. Written appearance is separate.",
                  "В личном профиле основателя региональной группы с подключённой библиотекой можно выбрать свободный портрет или вернуть исходный. Текстовое описание внешности хранится отдельно."),
                T("The choice stays on this device. A missing picture shows initials. A change of portrait leaves citizenship, membership and career history untouched.",
                  "Выбор сохранится на этом устройстве. Если картинки нет, появятся инициалы. Гражданство, членство и история карьеры останутся прежними."),
                "identity","portrait picture restore фотография портрет внешность")
        };
    }

    private sealed record BenchExample(string Description, DesignMaterial? Alternative = null);

    // Keep contextual data outside the searchable article text. A switch of person or
    // group must never turn last week's private budget into a search result.
    private BenchExample WorkbenchExample(string topic)
    {
        if (topic is not ("draft" or "quote" or "order") || !_organizationMode.Visible ||
            _careerPanel.Visible || _world.SelectedOrganizationId is not { } id || !_simulator.IsPlayerControlled(id) ||
            _designSector.ItemCount == 0 || DesignSector() is not { } sector) return null;
        var group = GetSelectedOrganization();
        var draft = _editedDesign is { } design ? _world.StandDesigns.FirstOrDefault(d => d.Id == design && d.OwnerId == id) : null;
        if (_editedDesign != null && draft == null) return null;
        string T(string en, string ru) => BiographyText(en, ru);
        var label = group.Name + "   /   " + SectorShortName(sector);
        if (topic == "order")
        {
            // Matchday can be reviewing an earlier paid revision or a shared proposal.
            // Never substitute the next unbooked home game for the open payment slip.
            var onMatchday = _workspaces[Workspace.Matchday].IsVisibleInTree();
            var match = onMatchday ? SelectedMatchdayFixture() : WorkshopEstimateFixture(group);
            if (match == null) return null;
            var date = MatchDate(match.Date) + "   /   " + FixtureLabel(match);
            if (onMatchday && _homeOrderFixtureId == match.Id && _homeOrderSheet.IsVisibleInTree())
                return new(date + "\n" + _homeOrderPrice.Text);
            if (_simulator.ChoreographyFor(id, match.Id) is { } paid)
            {
                if (paid.Cancellation != null)
                    return new(date + "\n" + T("Order cancelled. Look up the refund in the cashbook.",
                        "Заказ отменён. Проверьте сумму возврата в кассе."));
                if (paid.Partner != null || paid.OrganizationId != id || paid.SecondSector != null) return null;
                return new(date + "\n" + (paid.Design == null ? paid.LayoutLabel : "r" + paid.Design.Revision)
                    + T(" · paid ", " · оплачено ") + Money(paid.Cost) + T(". Editing keeps this order intact.",
                        ". Правки эскиза не изменят заказ."));
            }
            if (onMatchday) return null;
            if (draft == null || !SavedStandMatchesDraft(draft))
                return new(date + "\n" + T("Save the current artwork before reviewing a new order.",
                    "Чтобы проверить заказ для текущего эскиза, сначала сохраните его."));
            var cost = _simulator.EstimateStandDesign(draft.Id, draft.Latest.Number);
            if (!cost.IsValid) return null;
            return new(date + "\n" + "r" + draft.Latest.Number + "   /   " +
                (match.Date.DayNumber - _world.CurrentDate.DayNumber < cost.PreparationDays
                    ? T("Too late to prepare this revision. Try a later fixture.", "Сделать эту версию уже не успеют. Выберите более поздний матч.")
                    : T("Start by ", "Начать до ") + MatchDate(match.Date.AddDays(-cost.PreparationDays))));
        }
        if (_draftLayers.Count == 0)
            return new(label + "\n" + T("The sheet is blank. Try First banner or place a stencil to see the cost.",
                "Холст пуст. Попробуйте «Первый баннер» или возьмите трафарет, чтобы увидеть цену."));
        if (topic == "draft")
        {
            var state = draft == null ? T("Unsaved", "Не сохранён")
                : SavedStandMatchesDraft(draft) ? T("Saved", "Сохранён") + " · r" + draft.Latest.Number
                : T("Changed since r", "Есть изменения после r") + draft.Latest.Number;
            return new(label + "\n" + state + T($"   /   Layers · {_draftLayers.Count}. Move with arrows, resize with Shift + arrows.",
                $"   /   Слоёв · {_draftLayers.Count}. Стрелки сдвигают слой, Shift со стрелками меняет размер."));
        }
        var quote = _simulator.EstimateStandDesign(id, sector.Id, _draftLayers);
        if (!quote.IsValid) return new(label + "\n" + WorkshopDesignReason(quote.Problems.First()));
        var line = label + T(" · solo ", " · без партнёра ") + Money(quote.Budget) + "   /   " + ProductionBalance(group.Cash - quote.Budget);
        var other = OtherCutQuotes(group).Where(q => q.Quote.IsValid && q.Quote.Budget != quote.Budget)
            .OrderBy(q => q.Quote.Budget).FirstOrDefault();
        if (other.Quote == null) return new(line + "\n" + T("Holders needed · ", "Нужно держателей · ") + quote.MinimumParticipants
            + "   /   " + PreparationTime(quote.PreparationDays));
        return new(line + "\n" + WorkshopDesignMaterial(_draftLayers[_selectedLayer].Material) + " → " +
            WorkshopDesignMaterial(other.Material) + T(" · total ", " · всего ") + Money(other.Quote.Budget)
            + T(" · quality ", " · качество ") + quote.EstimatedQuality + " → " + other.Quote.EstimatedQuality + "/100", other.Material);
    }

    private async void ShowQuotedCut(DesignMaterial material)
    {
        if (!_materialComparison.IsVisibleInTree()) return;
        _materialComparison.Folded = false;
        RefreshMaterialComparison();
        var choice = _alternativeCuts[material];
        for (int pass=0; pass<3; pass++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(choice) || !choice.IsVisibleInTree() || choice.Disabled) return;
        choice.GrabFocus();
        // Focus initially scrolls to the foldout, whose title and quote can wrap.
        // Centre the actual line after the automatic reveal has settled.
        if (_materialComparison.GetParent().GetParent() is not ScrollContainer well) return;
        var tree = GetTree();
        for (int pass=0; pass<2; pass++) await ToSignal(tree, SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(choice) || !choice.HasFocus() || !choice.IsVisibleInTree() || !IsInstanceValid(well)) return;
        well.ScrollVertical += Mathf.RoundToInt(choice.GetGlobalRect().GetCenter().Y - well.GetGlobalRect().GetCenter().Y);
        _campaignScroll.EnsureControlVisible(well);
    }

    private string HandbookSubject(Control source)
    {
        for (Node owner = source; owner is Control; owner = owner.GetParent())
        {
            var name = owner.Name.ToString();
            if (name.StartsWith("goods-",StringComparison.Ordinal)) return "goods";
            if (name is "design-projects" || name.StartsWith("project-",StringComparison.Ordinal)) return "projects";
            if (name.StartsWith("art-",StringComparison.Ordinal)) return "artist";
            if (name.StartsWith("portrait-",StringComparison.Ordinal)) return "portrait";
            if (name.StartsWith("regional-",StringComparison.Ordinal) || name.StartsWith("access-",StringComparison.Ordinal)
                || name == "ownership-follow") return "review";
            if (name.StartsWith("museum-wish",StringComparison.Ordinal) || name is "museum-pin" or "front-keepsake")
                return "collection";
            if (name.StartsWith("stub-",StringComparison.Ordinal) || name is "passport-auction" or "read-ticket-box")
                return "charity";
            if (_careerPanel.Visible && name.StartsWith("print-",StringComparison.Ordinal)) return "publication";
            if (name.StartsWith("self-",StringComparison.Ordinal) || name.StartsWith("profile-tab-",StringComparison.Ordinal)) return "identity";
            if (name.StartsWith("signature-",StringComparison.Ordinal)) return "byline";
            if (name.StartsWith("official-",StringComparison.Ordinal)) return "reply";
            if (name.StartsWith("sport-",StringComparison.Ordinal) || name == "read-sport") return "court";
            if (name.StartsWith("pair-",StringComparison.Ordinal)) return "paired";
            if (name.StartsWith("ticket-return",StringComparison.Ordinal)) return "refund";
            if (name.StartsWith("guest-",StringComparison.Ordinal) || name == "career-guest-visit") return "guest";
            if (name.StartsWith("practice-",StringComparison.Ordinal) || name is "service-timeline" or "service-open") return "practice";
            if (name is "design-away-study" or "design-run-study" or "matchday-run-study") return "rehearsal";
        }
        if (_careerPanel.Visible) return "career";
        for (Node node = source; node is Control; node = node.GetParent())
        {
            var key = node.Name.ToString();
            if (key is "design-save" or "hq-work-bench" or "hq-workshop-order") return "draft";
            if (key is "workshop-review-saved-design" or "matchday-choreography-commit" or "home-order-defer" or "home-order-sheet"
                or "matchday-cancel-display" or "stand-edition-order") return "order";
            if (key is "workshop-materials" or "order-material-lot") return "stock";
            if (key is "workshop-cut-price" or "design-order-summary" or "stand-edition-quote" or "workshop-alternatives"
                || key.StartsWith("workshop-compare-",StringComparison.Ordinal)) return "quote";
            if (key is "hq-meeting-table" or "nav-group") return "council";
            if (key is "hq-archive-cabinet") return "archive";
            if (key is "hq-banner-shelf") return "banner";
            if (key is "hq-noticeboard" or "hq-travel-map" or "nav-world") return "calendar";
            if (key is "nav-overview") return "hq";
            if (key is "nav-culture") return "draft";
            if (key is "nav-matchday" or "hq-agenda") return "stand";
            if (key is "nav-relationships") return "relations";
            if (key is "nav-records" or "hq-cashbook" or "hq-rent-cashbook") return "funds";
            if (key is "nav-museum" or "hq-history") return "museum";
            if (key.StartsWith("travel-") || key is "matchday-cancel-travel") return "travel";
        }
        var workspace = _workspaces.FirstOrDefault(entry => entry.Value.Visible).Key;
        return workspace switch
        {
            Workspace.Group => "council",
            Workspace.Matchday => "stand",
            Workspace.Relationships => "relations",
            Workspace.Culture => _workshopTabs.CurrentTab switch { 1 => "banner", 2 => "museum", _ => "draft" },
            Workspace.Museum => "museum",
            Workspace.World => "calendar",
            Workspace.Records => _readingKey == "archive" ? "archive" : "funds",
            _ => "hq"
        };
    }

    private void OpenHandbook()
    {
        var viewport = GetViewport();
        var origin = viewport.GuiGetFocusOwner();
        // Disabled actions cannot receive keyboard focus. F1 while pointing at one
        // uses the same explanation that the active command received from simulation.
        Control blocked = viewport.GuiGetHoveredControl();
        while (blocked != null && blocked is not Button { Disabled:true }) blocked = blocked.GetParentControl();
        var reason = blocked?.TooltipText;
        var context = HandbookSubject(blocked ?? origin);
        if (_toolSwitch.ButtonPressed)
        {
            CloseToolStrip();
            origin = _toolSwitch;
        }
        var entries = HandbookEntries();
        string T(string en, string ru) => BiographyText(en, ru);
        var categories = new[] { T("All topics","Все темы"), T("People and money","Люди и деньги"),
            T("Making a display","Подготовка перформанса"), T("Matchday and records","Матчи и история") };
        var book = new Window { Name = "campaign-handbook", Transient = true, Exclusive = true,
            Borderless = true, Theme = _campaignFrame, Title = T("Handbook","Справочник"), Visible = false };
        AddChild(book);
        var panel = new PanelContainer();
        book.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        TerracePresentation.UseStyle(panel,"panel",TerraceDesign.FlatStyle(TerraceDesign.Base,TerraceDesign.Rule,23,17));
        var sheet = ColumnBody(panel);
        sheet.AddThemeConstantOverride("separation",16);
        var binding = Columns(sheet,16);
        var title = BoldLabel(binding,book.Title.ToUpper(UiCulture),32,TerraceDesign.Text);
        title.AddThemeFontOverride("font",_displayFont);
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;

        void Close()
        {
            if (!book.Visible) return;
            book.Hide();
            book.QueueFree();
            if (IsInstanceValid(origin) && origin.IsVisibleInTree()) origin.GrabFocus();
            else _toolSwitch.GrabFocus();
        }
        Button Command(Container parent, string name, string text, Action action)
        {
            var b = AddButton(parent,text,action);
            b.Name = "handbook-" + name;
            b.CustomMinimumSize = new Vector2(0,44);
            b.AddThemeFontSizeOverride("font_size",19);
            return b;
        }
        AddWalkCommand(binding,Close);
        Action<string> go = null;
        Command(binding,"context",T("Current screen","Текущий экран"), () => go(context));
        Command(binding,"close",T("Back to game    Esc","Вернуться в игру    Esc"), Close);

        var spread = Columns(sheet,18);
        spread.SizeFlagsVertical = SizeFlags.ExpandFill;
        var rail = ColumnBody(spread,.82f);
        rail.AddThemeConstantOverride("separation",10);
        var search = new LineEdit { Name = "handbook-search", PlaceholderText = T("Find a term…","Найти термин…"),
            ClearButtonEnabled = true, CustomMinimumSize = new Vector2(0,49), MaxLength = 100 };
        search.AccessibilityName = search.PlaceholderText;
        search.AddThemeFontSizeOverride("font_size",22);
        rail.AddChild(search);
        var category = new OptionButton { Name = "handbook-section", AccessibilityName = T("Subject","Раздел"),
            CustomMinimumSize = new Vector2(0,46) };
        rail.AddChild(category);
        foreach (var categoryName in categories) category.AddItem(categoryName);
        category.AddThemeFontSizeOverride("font_size",20);
        var results = NewList(100);
        results.Name = "handbook-results";
        results.SizeFlagsVertical = SizeFlags.ExpandFill;
        results.AddThemeFontSizeOverride("font_size",22);
        results.AddThemeConstantOverride("v_separation",12);
        results.AddThemeColorOverride("font_color",TerraceDesign.Text);
        results.AddThemeColorOverride("font_selected_color",TerraceDesign.Base);
        TerracePresentation.UseStyle(results,"panel",TerraceDesign.FlatStyle(TerraceDesign.Panel,TerraceDesign.Rule,13,12));
        foreach (var state in new[] { "selected", "selected_focus" })
            TerracePresentation.UseStyle(results,state,TerraceDesign.FlatStyle(TerraceDesign.Focus,TerraceDesign.Focus,5,4));
        rail.AddChild(results);
        var clear = Command(rail,"clear",T("Clear search and filters","Сбросить поиск и фильтры"), () =>
        {
            go(context);
            search.GrabFocus();
        });
        var right = ColumnBody(spread,1.8f);
        var clip = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill, FollowFocus = true };
        right.AddChild(clip);
        var leaf = DocumentSurface(clip,"document",Sheet,1,29,25);
        leaf.GetParent<PanelContainer>().SizeFlagsVertical = SizeFlags.ExpandFill;
        leaf.AddThemeConstantOverride("separation",15);
        var photo = new TextureRect { Name = "handbook-print", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered, MouseFilter = MouseFilterEnum.Ignore };
        leaf.AddChild(photo);
        var section = BoldLabel(leaf,"",19,Burgundy);
        section.AddThemeFontOverride("font",_figureFont);
        Rule(leaf,Burgundy,2);
        var heading = EditorialLabel(leaf,"",39,Ink);
        heading.Name = "handbook-heading";
        var body = OverviewLabel(leaf,"",24,Ink);
        body.Name = "handbook-definition";
        var block = BoldLabel(leaf,"",21,Burgundy);
        block.Name = "handbook-reason";
        Rule(leaf,RuleInk,1);
        var expand = Command(leaf,"details",T("Practical example","Пример"),() => { });
        expand.ToggleMode = true;
        expand.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        expand.ButtonPressed = true;
        var note = EditorialLabel(leaf,"",23,Ink);
        expand.Toggled += opened => note.Visible = opened;
        note.Name = "handbook-example";
        var actions = Columns(right,10);
        string related = "";
        var next = Command(actions,"related","",() => go(related));
        next.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Entry active = null;
        var jump = Command(actions,"open","",() =>
        {
            if (active?.Page is not { } target || !_organizationMode.Visible ||
                !_navigationButtons.TryGetValue(target,out var tab) || tab.Disabled) return;
            Close();
            if (active.Id is "draft" or "quote")
            {
                var compare = WorkbenchExample(active.Id)?.Alternative;
                OpenWorkBench();
                if (compare is { } material) ShowQuotedCut(material);
            }
            else if (active.Id == "banner") OpenBannerShelf();
            else if (active.Id == "archive") OpenArchiveCabinet();
            else if (active.Id == "council") OpenMeetingTable();
            else if (active.Id == "calendar") OpenTravelMap();
            else
            {
                ShowWorkspace(target);
                tab.GrabFocus();
            }
        });
        jump.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        StylePrimaryAdvance(jump);
        void Read(Entry item)
        {
            active = item;
            book.SetMeta("topic",item?.Id ?? "");
            clip.ScrollVertical = 0;
            photo.Texture = item == null ? null : PhaseSixArt.Environment(item.Picture);
            photo.Visible = photo.Texture != null;
            section.Text = categories[item?.Section ?? category.Selected].ToUpper(UiCulture);
            heading.Text = item?.Heading ?? T("No matching topics","Ничего не найдено");
            body.Text = item?.Text ?? T("Try one keyword or clear the section filter.","Попробуйте одно слово или сбросьте фильтр раздела.");
            block.Visible = item?.Id == context && !string.IsNullOrWhiteSpace(reason);
            block.Text = block.Visible ? T("This action is unavailable. ","Действие недоступно. ") + reason : "";
            expand.Visible = item != null;
            var example = item == null ? null : WorkbenchExample(item.Id);
            note.Text = example?.Description ?? item?.Example ?? "";
            expand.Text = example == null ? T("Practical example","Пример")
                : item.Id == "order" ? T("For this fixture","К этому матчу") : T("At your workbench","На вашем верстаке");
            related = item?.Related;
            actions.Visible = item != null;
            if (item == null) return;
            next.Text = T("See also","См. также") + "   →   " + entries.Single(row => row.Id == related).Heading;
            jump.Visible = false;
            if (item.Page is { } target && _organizationMode.Visible && _navigationButtons.TryGetValue(target,out var tab))
            {
                jump.Text = example?.Alternative is { } material
                    ? T("Compare","Сравнить") + "   →   " + WorkshopDesignMaterial(material)
                    : T("Open","Открыть") + "   →   " + tab.Text;
                jump.Visible = true;
                jump.Disabled = tab.Disabled;
                jump.TooltipText = tab.Disabled ? tab.TooltipText : "";
            }
        }
        Entry[] shown = entries;
        void Filter(string preferred)
        {
            var all = string.IsNullOrWhiteSpace(search.Text);
            shown = entries.Where(it => category.Selected == 0 || it.Section == category.Selected)
                .Select(it => (Topic:it, Score:it.MatchScore(search.Text)))
                .Where(hit => all || hit.Score > 0).OrderByDescending(hit => hit.Score)
                .Select(hit => hit.Topic).ToArray();
            results.Clear();
            foreach (var entry in shown) results.AddItem(entry.Heading);
            var position = Math.Max(0,Array.FindIndex(shown,x => x.Id == preferred));
            if (shown.Length > 0)
            {
                results.Select(position);
                results.EnsureCurrentIsVisible();
            }
            Read(shown.ElementAtOrDefault(position));
            clear.Disabled = category.Selected == 0 && search.Text.Length == 0;
        }
        go = key =>
        {
            category.Select(0);
            search.Text = "";
            Filter(key);
        };
        search.TextChanged += _ => Filter(null);
        search.TextSubmitted += _ => { if (shown.Length > 0) results.GrabFocus(); };
        category.ItemSelected += _ => Filter(active?.Id);
        results.ItemSelected += index => Read(shown[index]);
        book.CloseRequested += Close;
        book.WindowInput += e =>
        {
            if (e is InputEventKey { Pressed: true, Echo:false, Keycode:Key.Escape or Key.F1 })
            {
                book.SetInputAsHandled();
                Close();
            }
        };
        book.PopupCenteredRatio(1);
        void Fit()
        {
            if (!book.Visible) return;
            var area = (Rect2I)viewport.GetVisibleRect();
            if (book.IsEmbedded())
            {
                book.Position = area.Position;
                book.Size = area.Size;
            }
            photo.CustomMinimumSize = new Vector2(0,Math.Clamp(book.Size.Y * .25f,100,310));
        }
        viewport.SizeChanged += Fit;
        book.TreeExiting += () => viewport.SizeChanged -= Fit;
        Fit();
        go(context);
        search.GrabFocus();
    }
}
