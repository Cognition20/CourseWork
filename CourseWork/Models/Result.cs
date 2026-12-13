using System.Text;

namespace CourseWork.Models;

// Результати одного прогону моделі
public sealed class Result
{
    public int Masters { get; init; }
    public int[] Arrived { get; } = new int[3];     // згенеровано
    public int[] Rejected { get; } = new int[3];    // відхилено (черга заповнена)
    public int[] Started { get; } = new int[3];     // ремонт розпочато
    public int[] CompletedByClass { get; } = new int[3];   // ремонт завершено
    public double[] SumWait { get; } = new double[3];
    public double[] SumService { get; } = new double[3];   // сума тривалостей завершених ремонтів
    public List<WaitRecord> Waits { get; } = new();   // очікування кожної заявки (за порядком початку ремонту)
    public double AreaQueue { get; set; }
    public double AreaBusy { get; set; }
    public double ObservedTime { get; set; }

    public int Generated => Arrived.Sum();
    public int Completed => CompletedByClass.Sum();
    public int InService => Started.Sum() - Completed;                      // ще ремонтуються на момент зупинки
    public int LeftInQueue => Generated - Rejected.Sum() - Started.Sum();   // залишилися в черзі
    public double CompletedPercent => Generated == 0 ? 0 : 100.0 * Completed / Generated;

    public double AvgWait(int k) => Started[k] == 0 ? 0 : SumWait[k] / Started[k];
    public double AvgWait() => Started.Sum() == 0 ? 0 : SumWait.Sum() / Started.Sum();
    public double AvgService() => Completed == 0 ? 0 : SumService.Sum() / Completed;
    public double AvgQueueLength => ObservedTime <= 0 ? 0 : AreaQueue / ObservedTime;
    public double Utilization => ObservedTime <= 0 ? 0 : AreaBusy / (Masters * ObservedTime);
    public double RejectProbability => Generated == 0 ? 0 : (double)Rejected.Sum() / Generated;

    public override string ToString()
    {
        var names = new[] { "термінові", "гарантійні", "стандартні" };
        var sb = new StringBuilder();
        for (var k = 0; k < 3; k++)
            sb.AppendLine($"{names[k],-11}: надійшло {Arrived[k]}, відхилено {Rejected[k]}, " +
                          $"відремонтовано {CompletedByClass[k]}, сер. очікування {FormatHours(AvgWait(k))}");
        sb.AppendLine($"Кількість згенерованих заявок:   {Generated}");
        sb.AppendLine($"Кількість відремонтованих:       {Completed} ({CompletedPercent:F2}%)");
        sb.AppendLine($"Залишилось у черзі:              {LeftInQueue}");
        sb.AppendLine($"Залишилось у ремонті:            {InService}");
        sb.AppendLine($"Відхилено (черга заповнена):     {Rejected.Sum()}");
        sb.AppendLine($"Середній час очікування (усі):   {FormatHours(AvgWait())}");
        sb.AppendLine($"Середній час ремонту:            {FormatHours(AvgService())}");
        sb.AppendLine($"Середній час у системі:          {FormatHours(AvgWait() + AvgService())}");
        sb.AppendLine($"Середня довжина черги:           {AvgQueueLength:F4}");
        sb.AppendLine($"Завантаження майстрів:           {Utilization:P2}");
        sb.Append($"Ймовірність відмови:             {RejectProbability:P2}");
        return sb.ToString();
    }
    
    public static string FormatHours(double hours)
    {
        var totalMinutes = (long)Math.Round(hours * 60);
        return $"{totalMinutes / 60} год {totalMinutes % 60:D2} хв";
    }
}
