using CourseWork.Models;

namespace CourseWork;

// Подієва імітаційна модель СМО сервісного центру
public sealed class Simulation
{
    private static readonly double[] BaseClassPriority = { 3, 2, 1 }; // термінова, гарантійна, стандартна

    private readonly Config _cfg;
    private readonly Random _rng;
    private readonly PriorityQueue<Event, double> _calendar = new(); // календар подій
    private readonly List<Request> _queue = new(); // черга заявок
    private readonly Result _result;
    private readonly bool _byCount; // є обмеження за кількістю згенерованих заявок

    private double _now; // поточний модельний час
    private int _busy; // кількість зайнятих майстрів
    private int _nextId;
    private int _generated; // скільки заявок уже згенеровано

    public Simulation(Config cfg)
    {
        _cfg = cfg;
        _rng = new Random(cfg.Seed);
        _result = new Result { Masters = cfg.Masters };
        _byCount = cfg.MaxRequests > 0;
    }

    public Result Run()
    {
        var end = _cfg.EndTime > 0 ? _cfg.EndTime : double.PositiveInfinity;
        var timeLimitReached = false;

        // перші надходження для кожного з трьох потоків
        for (var k = 0; k < 3; k++) ScheduleArrival((RequestClass)k);

        while (_calendar.TryPeek(out var ev, out var time))
        {
            // ліміт заявок досягнуто: решта запланованих надходжень ігнорується
            if (ev.Type == EventType.Arrival && _byCount && _generated >= _cfg.MaxRequests)
            {
                _calendar.Dequeue();
                continue;
            }

            // час моделювання вичерпано: заявки, що лишилися, не обслуговуються
            if (time > end)
            {
                timeLimitReached = true;
                break;
            }

            _calendar.Dequeue();
            Accumulate(time); // інтеграли для статистики
            _now = time;

            if (ev.Type == EventType.Arrival) OnArrival(ev.Class);
            else OnDeparture(ev.Request!);
        }

        var finish = timeLimitReached ? end : _now;
        Accumulate(finish);
        _result.ObservedTime = finish - _cfg.WarmUp;
        return _result;
    }

    // Інтеграли довжини черги та кількості зайнятих майстрів (після прогріву)
    private void Accumulate(double to)
    {
        double from = Math.Max(_now, _cfg.WarmUp);
        if (to <= from) return;
        double dt = to - from;
        _result.AreaQueue += _queue.Count * dt;
        _result.AreaBusy += _busy * dt;
    }

    private void OnArrival(RequestClass c)
    {
        _generated++;
        ScheduleArrival(c); // наступне надходження цього ж потоку
        var record = _now >= _cfg.WarmUp;
        if (record) _result.Arrived[(int)c]++;

        var request = new Request
        {
            Id = ++_nextId,
            Class = c,
            Urgency = _rng.Next(1, 6),
            ArrivalTime = _now,
            // для гарантійних заявок розігрується залишок гарантійного строку (рівномірно від 0 до максимуму)
            WarrantyDeadline = c == RequestClass.Warranty
                ? _now + _rng.NextDouble() * _cfg.MaxWarrantyRemaining
                : 0.0
        };

        if (_busy < _cfg.Masters)
            StartService(request); // є вільний майстер
        else if (_queue.Count < _cfg.QueueCapacity)
            _queue.Add(request); // стає в чергу
        else if (record)
            _result.Rejected[(int)c]++; // відмова
    }

    private void OnDeparture(Request finished)
    {
        _busy--; // майстер звільнився
        if (finished.ArrivalTime >= _cfg.WarmUp)
        {
            var k = (int)finished.Class;
            _result.CompletedByClass[k]++;
            _result.SumService[k] += finished.ServiceTime;
        }

        if (_queue.Count == 0) return;

        // відносний пріоритет: вибираємо заявку з найбільшим поточним пріоритетом
        var next = _queue.MaxBy(r => Priority(r, _now))!;
        _queue.Remove(next);
        StartService(next);
    }

    private void StartService(Request r)
    {
        _busy++;
        r.ServiceTime = Exponential(_cfg.MeanService[(int)r.Class]);

        if (r.ArrivalTime >= _cfg.WarmUp)
        {
            var k = (int)r.Class;
            _result.Started[k]++;
            _result.SumWait[k] += _now - r.ArrivalTime;
            _result.Waits.Add(new WaitRecord(_result.Waits.Count + 1, r.Class, r.Urgency,
                r.ArrivalTime, _now - r.ArrivalTime));
        }

        _calendar.Enqueue(new Event(EventType.Departure, r.Class, r), _now + r.ServiceTime);
    }

    // Функція пріоритету: вид заявки + терміновість + час очікування + близькість кінця гарантії
    private double Priority(Request r, double now) =>
        _cfg.WeightClass * BaseClassPriority[(int)r.Class] / 3.0
        + _cfg.WeightUrgency * r.Urgency / 5.0
        + _cfg.WeightWaiting * (now - r.ArrivalTime) / _cfg.MaxWaiting
        + _cfg.WeightWarranty * WarrantyFactor(r, now);

    // Чим ближче кінець гарантійного строку, тим ближче значення до 1 (для не гарантійних заявок – 0)
    private double WarrantyFactor(Request r, double now)
    {
        if (r.Class != RequestClass.Warranty) return 0.0;
        var remaining = Math.Max(0.0, r.WarrantyDeadline - now);
        return 1.0 - Math.Min(remaining, _cfg.MaxWarrantyRemaining) / _cfg.MaxWarrantyRemaining;
    }

    private void ScheduleArrival(RequestClass c) =>
        _calendar.Enqueue(new Event(EventType.Arrival, c, null),
            _now + Exponential(1.0 / _cfg.Lambda[(int)c]));

    // Експоненціальний розподіл методом оберненої функції
    private double Exponential(double mean) => -mean * Math.Log(1.0 - _rng.NextDouble());
}