using System.Globalization;
using System.Text;
using CourseWork.Models;


// ============================================================
//  Імітаційна модель багатопотокової СМО з відносним пріоритетом
//  (сервісний центр з ремонту електронної техніки)
//  Метод: подієва імітація з просуванням часу до найближчої події.
//  Багатопоточність не потрібна: уся модель працює в одному потоці.
//
//  Режими роботи:
//    1 – одиночний запуск з введенням параметрів;
//    2 – серія експериментів: перебір наборів вагових коефіцієнтів
//        і кількостей заявок (для розділу 6 «Дослідження моделі»).
//
//  Умови зупинки (можна задати одну або обидві):
//    - максимальна кількість згенерованих заявок;
//    - тривалість моделювання в годинах.
//  Якщо час вичерпався, заявки, що не встигли обслужитися,
//  залишаються в черзі або в ремонті, і це відображається в результатах.
//
//  Вихідні файли:
//    results.csv        – показники кожного прогону (дописується);
//    waits/*.csv        – час очікування кожної заявки (для графіків).
// ============================================================

namespace CourseWork;

class Program
{
    static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        var def = new Config();
        string[] classNames = { "термінові", "гарантійні", "стандартні" };

// Набори вагових коефіцієнтів для факторного експерименту: (вид заявки, терміновість, очікування, строк гарантії)
        var weightSets = new List<WeightSet>
        {
            new("parity", "Паритет", 1.0, 1.0, 1.0, 1.0),
            new("class", "Перевага виду заявки", 2.0, 0.5, 0.5, 0.5),
            new("urgency", "Перевага терміновості", 0.5, 2.0, 0.5, 0.5),
            new("waiting", "Перевага очікування", 0.5, 0.5, 2.0, 0.5),
            new("warranty", "Перевага строку гарантії", 0.5, 0.5, 0.5, 2.0),
        };

        Console.WriteLine("=== Імітаційна модель СМО сервісного центру ===");
        Console.WriteLine("(щоб залишити значення за замовчуванням, натисніть Enter)");
        Console.WriteLine();
        var mode = ReadInt("Режим роботи: 1 – одиночний запуск, 2 – серія експериментів [1]: ", 1);

        if (mode == 2) RunSeries();
        else RunSingle();

// ============================ Режим 1 ============================

        void RunSingle()
        {
            var queueCapacity = ReadInt($"Введіть максимальну кількість заявок у черзі [{def.QueueCapacity}]: ",
                def.QueueCapacity);
            var masters = ReadInt($"Введіть кількість майстрів (каналів обслуговування) [{def.Masters}]: ",
                def.Masters);

            int maxRequests;
            double endTime;
            while (true)
            {
                maxRequests = ReadInt(
                    "Введіть максимальну кількість заявок, які можуть бути згенеровані\n" +
                    "(0 – без обмеження) [100]: ", 100, 0);
                endTime = ReadDouble(
                    "Введіть тривалість моделювання, год\n" +
                    "(0 – без обмеження: після ліміту заявок модель дообслужить усі заявки) [0]: ", 0, allowZero: true);
                if (maxRequests > 0 || endTime > 0) break;
                Console.WriteLine("  Потрібно задати хоча б одне обмеження: кількість заявок або час.");
            }

            double warmUp = 0;
            if (endTime > 0 && maxRequests == 0)
                warmUp = ReadDouble("Введіть тривалість прогріву, год (для сталого режиму) [0]: ", 0, allowZero: true);

            var replications = ReadInt("Введіть кількість повторів моделювання [10]: ", 10);
            var (lambda, meanService) = ReadFlows();

            double wClass = def.WeightClass,
                wUrgency = def.WeightUrgency,
                wWaiting = def.WeightWaiting,
                wWarranty = def.WeightWarranty;
            if (ReadInt("Змінити вагові коефіцієнти пріоритету? (1 – так, 0 – ні) [0]: ", 0, 0) == 1)
            {
                wClass = ReadDouble($"  Вага виду заявки [{wClass}]: ", wClass, allowZero: true);
                wUrgency = ReadDouble($"  Вага терміновості [{wUrgency}]: ", wUrgency, allowZero: true);
                wWaiting = ReadDouble($"  Вага часу очікування [{wWaiting}]: ", wWaiting, allowZero: true);
                wWarranty = ReadDouble($"  Вага близькості кінця гарантійного строку [{wWarranty}]: ", wWarranty,
                    allowZero: true);
            }

            var cfg = new Config
            {
                QueueCapacity = queueCapacity, Masters = masters,
                MaxRequests = maxRequests, EndTime = endTime, WarmUp = warmUp,
                Lambda = lambda, MeanService = meanService,
                WeightClass = wClass, WeightUrgency = wUrgency, WeightWaiting = wWaiting, WeightWarranty = wWarranty
            };

            var results = RunReplications(cfg, replications);

            Console.WriteLine();
            Console.WriteLine("=== Результат першого прогону ===");
            Console.WriteLine(results[0]);

            Console.WriteLine();
            Console.WriteLine($"=== Середнє за {replications} повторів (з 95% довірчим інтервалом) ===");
            PrintSummary(results);

            SaveCsv("results.csv", cfg, results, "custom");
            Directory.CreateDirectory("waits");
            SaveWaits("waits/waits_single.csv", results[0]);

            Console.WriteLine();
            Console.WriteLine(
                "Результати дописано у results.csv, час очікування заявок збережено у waits/waits_single.csv");
        }

// ============================ Режим 2 ============================

        void RunSeries()
        {
            var queueCapacity = ReadInt($"Введіть максимальну кількість заявок у черзі [{def.QueueCapacity}]: ",
                def.QueueCapacity);
            var masters = ReadInt($"Введіть кількість майстрів [{def.Masters}]: ", def.Masters);
            var counts = ReadIntList("Введіть кількості заявок через кому [50,75,100]: ", new[] { 50, 75, 100 });
            var endTime = ReadDouble(
                "Введіть тривалість моделювання, год (0 – без обмеження, модель дообслужить усі заявки) [0]: ",
                0, allowZero: true);
            var replications = ReadInt("Введіть кількість повторів для кожної комбінації [10]: ", 10);
            var (lambda, meanService) = ReadFlows();

            if (ReadInt("Змінити набори вагових коефіцієнтів? (1 – так, 0 – ні) [0]: ", 0, 0) == 1)
            {
                for (var i = 0; i < weightSets.Count; i++)
                {
                    var s = weightSets[i];
                    Console.WriteLine($"  Набір «{s.Name}»:");
                    var wc = ReadDouble($"    вага виду заявки [{s.Class}]: ", s.Class, allowZero: true);
                    var wu = ReadDouble($"    вага терміновості [{s.Urgency}]: ", s.Urgency, allowZero: true);
                    var ww = ReadDouble($"    вага очікування [{s.Waiting}]: ", s.Waiting, allowZero: true);
                    var wg = ReadDouble($"    вага строку гарантії [{s.Warranty}]: ", s.Warranty, allowZero: true);
                    weightSets[i] = s with { Class = wc, Urgency = wu, Waiting = ww, Warranty = wg };
                }
            }

            Directory.CreateDirectory("waits");
            var table = new Dictionary<(string Set, int N), List<Result>>();

            Console.WriteLine();
            foreach (var set in weightSets)
            {
                foreach (var n in counts)
                {
                    var cfg = new Config
                    {
                        QueueCapacity = queueCapacity, Masters = masters,
                        MaxRequests = n, EndTime = endTime,
                        Lambda = lambda, MeanService = meanService,
                        WeightClass = set.Class, WeightUrgency = set.Urgency, WeightWaiting = set.Waiting,
                        WeightWarranty = set.Warranty
                    };
                    var rs = RunReplications(cfg, replications);
                    table[(set.Id, n)] = rs;

                    SaveCsv("results.csv", cfg, rs, set.Id);
                    SaveWaits($"waits/waits_{set.Id}_{n}.csv", rs[0]);
                    Console.WriteLine($"  виконано: набір «{set.Name}», {n} заявок");
                }
            }

            Console.WriteLine();
            PrintTable("Середній час очікування", counts, table, r => r.AvgWait(), Result.FormatHours);
            PrintTable("Середній час ремонту", counts, table, r => r.AvgService(), Result.FormatHours);
            PrintTable("Відсоток відремонтованих заявок, %", counts, table, r => r.CompletedPercent);
            PrintTable("Середня довжина черги", counts, table, r => r.AvgQueueLength);

            Console.WriteLine();
            Console.WriteLine("Усі прогони дописано у results.csv, час очікування заявок (перший повтор)");
            Console.WriteLine("збережено в папці waits/ – за цими файлами будуються графіки.");
        }

// Таблиця у стилі табл. 6.2–6.3 зразка: рядки – кількість заявок, стовпці – набори ваг
        void PrintTable(string title, int[] counts, Dictionary<(string Set, int N), List<Result>> table,
            Func<Result, double> selector, Func<double, string>? format = null)
        {
            format ??= x => x.ToString("F4");

            Console.WriteLine($"--- {title} ---");
            Console.Write($"{"Кількість заявок",-18}");
            foreach (var set in weightSets) Console.Write($"{set.Name,-27}");
            Console.WriteLine();

            var columnSums = new double[weightSets.Count];
            foreach (var n in counts)
            {
                Console.Write($"{n,-18}");
                for (var j = 0; j < weightSets.Count; j++)
                {
                    var mean = table[(weightSets[j].Id, n)].Average(selector);
                    columnSums[j] += mean;
                    Console.Write($"{format(mean),-27}");
                }

                Console.WriteLine();
            }

            Console.Write($"{"Середнє",-18}");
            foreach (var s in columnSums) Console.Write($"{format(s / counts.Length),-27}");
            Console.WriteLine();
            Console.WriteLine();
        }

// ============== Допоміжні функції введення/виведення ==============

        List<Result> RunReplications(Config baseCfg, int replications)
        {
            var list = new List<Result>();
            for (var i = 0; i < replications; i++)
                list.Add(new Simulation(baseCfg with { Seed = i + 1 }).Run()); // у кожному повторі своє зерно
            return list;
        }

        (double[] Lambda, double[] MeanService) ReadFlows()
        {
            var lambda = (double[])def.Lambda.Clone();
            var meanService = (double[])def.MeanService.Clone();
            if (ReadInt("Змінити інтенсивності потоків і середній час ремонту? (1 – так, 0 – ні) [0]: ", 0, 0) == 1)
            {
                for (var k = 0; k < 3; k++)
                {
                    lambda[k] = ReadDouble($"  Інтенсивність потоку «{classNames[k]}», заявок/год [{lambda[k]}]: ",
                        lambda[k]);
                    meanService[k] = ReadDouble($"  Середній час ремонту «{classNames[k]}», год [{meanService[k]}]: ",
                        meanService[k]);
                }
            }

            return (lambda, meanService);
        }

        void PrintSummary(List<Result> results)
        {
            PrintStat("Згенеровано заявок", results.Select(r => (double)r.Generated));
            PrintStat("Відремонтовано заявок", results.Select(r => (double)r.Completed));
            PrintStat("Відсоток відремонтованих заявок", results.Select(r => r.CompletedPercent));
            PrintStat("Залишилось у черзі (заявок)", results.Select(r => (double)r.LeftInQueue));
            PrintStat("Залишилось у ремонті (заявок)", results.Select(r => (double)r.InService));
            PrintStat("Відхилено заявок", results.Select(r => (double)r.Rejected.Sum()));
            PrintStat("Середній час очікування, усі", results.Select(r => r.AvgWait()), Result.FormatHours);
            PrintStat("  термінові", results.Select(r => r.AvgWait(0)), Result.FormatHours);
            PrintStat("  гарантійні", results.Select(r => r.AvgWait(1)), Result.FormatHours);
            PrintStat("  стандартні", results.Select(r => r.AvgWait(2)), Result.FormatHours);
            PrintStat("Середній час ремонту", results.Select(r => r.AvgService()), Result.FormatHours);
            PrintStat("Середня довжина черги (заявок)", results.Select(r => r.AvgQueueLength));
            PrintStat("Завантаження майстрів", results.Select(r => r.Utilization), r => r.ToString("P2"));
            PrintStat("Ймовірність відмови", results.Select(r => r.RejectProbability), r => r.ToString("P2"));
            var waits = results.Select(r => r.AvgWait()).ToList();
            if (waits.Count > 1)
            {
                var mean = waits.Average();
                var variance = waits.Sum(x => (x - mean) * (x - mean)) / (waits.Count - 1);
                Console.WriteLine($"{"Дисперсія часу очікування, год²",-42} {variance,12:F4}");
            }
        }

        static int ReadInt(string prompt, int defaultValue, int min = 1)
        {
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(s)) return defaultValue;
                if (int.TryParse(s, out var v) && v >= min) return v;
                Console.WriteLine($"  Некоректне значення: потрібне ціле число не менше {min}.");
            }
        }

        static int[] ReadIntList(string prompt, int[] defaultValue)
        {
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(s)) return defaultValue;
                var parts = s.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries);
                var list = new List<int>();
                var ok = parts.Length > 0;
                foreach (var p in parts)
                {
                    if (int.TryParse(p, out var v) && v > 0) list.Add(v);
                    else ok = false;
                }

                if (ok) return list.ToArray();
                Console.WriteLine("  Некоректне значення: потрібні додатні цілі числа через кому.");
            }
        }

        static double ReadDouble(string prompt, double defaultValue, bool allowZero = false)
        {
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(s)) return defaultValue;
                if (double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
                    && (allowZero ? v >= 0 : v > 0))
                    return v;
                Console.WriteLine(allowZero
                    ? "  Некоректне значення: потрібне невід’ємне число."
                    : "  Некоректне значення: потрібне додатне число.");
            }
        }

        static void PrintStat(string name, IEnumerable<double> values, Func<double, string>? format = null)
        {
            format ??= x => x.ToString("F4");

            var v = values.ToList();
            var mean = v.Average();
            var sd = v.Count > 1 ? Math.Sqrt(v.Sum(x => (x - mean) * (x - mean)) / (v.Count - 1)) : 0;
            var t = v.Count == 10 ? 2.262 : 1.96; // критерій Стьюдента (для n = 10)
            var half = t * sd / Math.Sqrt(v.Count);
            Console.WriteLine($"{name,-42} {format(mean),12} ± {format(half)}");
        }

// Показники кожного прогону дописуються у CSV (для факторного експерименту та регресії)
        static void SaveCsv(string path, Config cfg, List<Result> rs, string setName)
        {
            var inv = CultureInfo.InvariantCulture;
            var newFile = !File.Exists(path);
            var sb = new StringBuilder();
            if (newFile)
                sb.AppendLine(
                    "set_name,queue_capacity,masters,max_requests,end_time,w_class,w_urgency,w_waiting,w_warranty,seed," +
                    "generated,completed,completed_percent,left_in_queue,in_service,rejected," +
                    "avg_wait,avg_wait_urgent,avg_wait_warranty,avg_wait_standard," +
                    "avg_service,avg_queue_len,utilization,reject_prob");
            for (var i = 0; i < rs.Count; i++)
            {
                var r = rs[i];
                sb.AppendLine(string.Join(",",
                    setName,
                    cfg.QueueCapacity.ToString(inv), cfg.Masters.ToString(inv),
                    cfg.MaxRequests.ToString(inv), cfg.EndTime.ToString("F2", inv),
                    cfg.WeightClass.ToString(inv), cfg.WeightUrgency.ToString(inv), cfg.WeightWaiting.ToString(inv),
                    cfg.WeightWarranty.ToString(inv),
                    (i + 1).ToString(inv),
                    r.Generated.ToString(inv), r.Completed.ToString(inv), r.CompletedPercent.ToString("F4", inv),
                    r.LeftInQueue.ToString(inv), r.InService.ToString(inv), r.Rejected.Sum().ToString(inv),
                    r.AvgWait().ToString("F6", inv), r.AvgWait(0).ToString("F6", inv),
                    r.AvgWait(1).ToString("F6", inv), r.AvgWait(2).ToString("F6", inv),
                    r.AvgService().ToString("F6", inv), r.AvgQueueLength.ToString("F6", inv),
                    r.Utilization.ToString("F6", inv), r.RejectProbability.ToString("F6", inv)));
            }

            File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
        }

// Час очікування кожної заявки за порядком початку ремонту (для графіків типу рис. 6.8–6.11 зразка)
        static void SaveWaits(string path, Result r)
        {
            var inv = CultureInfo.InvariantCulture;
            string[] names = { "термінова", "гарантійна", "стандартна" };
            var sb = new StringBuilder();
            sb.AppendLine("order,class,urgency,arrival_time_h,wait_h");
            foreach (var w in r.Waits)
                sb.AppendLine(string.Join(",", w.Order.ToString(inv), names[(int)w.Class], w.Urgency.ToString(inv),
                    w.ArrivalTime.ToString("F4", inv), w.Wait.ToString("F4", inv)));
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }
    }
}