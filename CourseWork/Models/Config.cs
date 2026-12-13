namespace CourseWork.Models;

public record Config
{
    public double[] Lambda { get; init; } = { 0.6, 1.0, 1.2 };        // заявок на годину
    public double[] MeanService { get; init; } = { 1.0, 1.5, 2.0 };   // середній час ремонту, год
    public int Masters { get; init; } = 5;
    public int QueueCapacity { get; init; } = 30;

    // вагові коефіцієнти пріоритету
    public double WeightClass { get; init; } = 1.0;       // за вид заявки
    public double WeightUrgency { get; init; } = 0.5;     // за терміновість
    public double WeightWaiting { get; init; } = 0.75;    // за час очікування
    public double WeightWarranty { get; init; } = 0.5;
    public double MaxWaiting { get; init; } = 24.0;       // нормувальний час очікування, год
    public double MaxWarrantyRemaining { get; init; } = 72.0;

    // Умови зупинки (задається хоча б одна):
    //   MaxRequests > 0 – після цієї кількості згенерованих заявок нові не надходять;
    //   EndTime > 0     – моделювання зупиняється в цей момент, навіть якщо в системі
    //                     ще є необслужені заявки;
    //   MaxRequests > 0 і EndTime = 0 – модель дообслуговує всі заявки, що залишилися.
    public int MaxRequests { get; init; } = 100;
    public double EndTime { get; init; } = 0.0;
    public double WarmUp { get; init; } = 0.0;            // період прогріву, год
    public int Seed { get; init; } = 1;
}


