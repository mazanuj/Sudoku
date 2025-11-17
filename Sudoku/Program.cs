using System.Diagnostics;

namespace Sudoku;

internal static class Program
{
    private static readonly Lock Locker = new();

    private static async Task Main()
    {
        var matrix = new List<Cell>();
        //var input = "104000009030009000000000010020300000019000307000702050460000280900004500000076000";

        Console.WriteLine("Write numbers line-by-line and press ENTER...");
        var id = 1;
        for (var i = 0; i < 9; i++)
        {
            var line = (Console.ReadLine() ?? "000000000").Select(x => int.Parse(x.ToString())).ToArray();
            if (line.Length != 9)
                throw new ArgumentException("Each line must contain exactly 9 characters.");

            //var line = input.Substring(i * 9, 9).Select(x => int.Parse(x.ToString())).ToList();

            for (var j = 0; j < 9; id++, j++)
            {
                matrix.Add(new Cell
                {
                    Current = line[j],
                    Id = id,
                    Row = i,
                    Column = j,
                    Square = (i / 3) * 3 + (j / 3) + 1,
                    Possible = line[j] == 0 ? Enumerable.Range(1, 9).ToList() : []
                });
            }
        }

        ShowMatrix(matrix, true);
        Console.WriteLine("Press ENTER to start...");
        Console.ReadLine();

        var date = DateTime.Now;
        await BruteForce(matrix, new CancellationTokenSource());

        Console.WriteLine($"Solved in {DateTime.Now - date}");
        Console.WriteLine("Press ENTER to exit...");
        Console.ReadLine();
    }

    private static async Task BruteForce(List<Cell> matrix, CancellationTokenSource cts)
    {
        List<Cell> matrix_1 = [];
        matrix_1.AddRange(matrix.Select(x => new Cell(x)));

        var groupped = matrix_1
            .Where(x => x.Current == 0)
            .GroupBy(x => x.Possible.Count)
            .OrderBy(x => x.Key);
        foreach (var group in groupped)
        {
            if (cts.IsCancellationRequested) return;
            foreach (var cell in group)
            {
                if (cts.IsCancellationRequested) return;
                await Parallel.ForEachAsync(cell.Possible, cts.Token, async (i, token) =>
                {
                    if (token.IsCancellationRequested) return;
                    List<Cell> matrix_2 = [];
                    matrix_2.AddRange(matrix.Select(x => new Cell(x)));
                    var first = matrix_2.First(x => x.Id == cell.Id);

                    first.Current = i;
                    first.Possible = [];

                    switch (IterationProcess(matrix_2))
                    {
                        case ResultType.Done:
                            ShowMatrix(matrix_2, true);
                            await cts.CancelAsync();
                            break;
                        case ResultType.Error:
                            break;
                        case ResultType.ManyVariants:
                            await BruteForce(matrix_2, cts);
                            break;
                        case ResultType.InProgress:
                        default:
                            throw new ArgumentOutOfRangeException();
                    }
                }).ContinueWith(_ => { }, CancellationToken.None);
            }
        }
    }

    private static ResultType IterationProcess(IList<Cell> matrix)
    {
        ResultType resultType;
        do
        {
            ShowMatrix(matrix);
            resultType = Iteration(matrix);
        } while (resultType == ResultType.InProgress);

        return resultType;
    }

    private static ResultType Iteration(IList<Cell> matrix)
    {
        ClearBy(matrix, CellType.Row);
        ClearBy(matrix, CellType.Collumn);
        ClearBy(matrix, CellType.Square);

        var possible = matrix.Where(x => x is { Current: 0, Possible.Count: 1 }).ToList();
        foreach (var cell in possible)
        {
            cell.Current = cell.Possible[0];
            cell.Possible = [];
        }

        ShowMatrix(matrix);

        return CheckError(matrix)
            ? ResultType.Error
            : CheckComplete(matrix)
                ? ResultType.Done
                : possible.Count > 0
                    ? ResultType.InProgress
                    : ResultType.ManyVariants;
    }

    private static void ClearBy(IEnumerable<Cell> matrix, CellType type)
    {
        var grouped = matrix.GroupBy(x => type switch
        {
            CellType.Row => x.Row,
            CellType.Collumn => x.Column,
            _ => x.Square
        });

        foreach (var groupe in grouped)
        foreach (var cell in groupe.Where(x => x.Possible.Count != 0))
            cell.Possible = cell.Possible.Except(groupe.Where(x => x.Current != 0).Select(x => x.Current)).ToList();
    }

    private static bool CheckBy(IList<Cell> matrix, CellType type)
    {
        return matrix
            .GroupBy(x =>
                type switch
                {
                    CellType.Row => x.Row,
                    CellType.Collumn => x.Column,
                    _ => x.Square
                })
            .Aggregate(false, (current, grouped) =>
                current || matrix
                    .Where(x => type switch
                    {
                        CellType.Row => x.Row,
                        CellType.Collumn => x.Column,
                        _ => x.Square
                    } == grouped.Key)
                    .GroupBy(x => x.Current)
                    .Where(z => z.Key != 0)
                    .Any(x => x.Count() > 1));
    }

    private static void ShowMatrix(IList<Cell> matrix, bool full = false)
    {
        if (full)
        {
            Console.WriteLine();
            //Console.WriteLine(new string('=', 17));
            foreach (var group in matrix.GroupBy(x => x.Row))
            {
                foreach (var cell in group) Console.Write($"{cell.Current} ");
                Console.WriteLine();
            }

            //Console.WriteLine(new string('=', 17));
            Console.WriteLine();
        }
        else
            lock (Locker)
                Debug.WriteLine($"Completed: {matrix.Count(x => x.Current > 0)} / {matrix.Count}");
    }

    private static bool CheckError(IList<Cell> matrix)
    {
        var res = CheckBy(matrix, CellType.Row);
        res |= CheckBy(matrix, CellType.Collumn);
        res |= CheckBy(matrix, CellType.Square);
        res |= matrix.Any(x => x is { Current: 0, Possible.Count: 0 });

        return res;
    }

    private static bool CheckComplete(IEnumerable<Cell> matrix) => matrix.All(x => x.Current != 0);
}

internal class Cell
{
    internal Cell()
    {
    }

    internal Cell(Cell cell)
    {
        Id = cell.Id;
        Row = cell.Row;
        Column = cell.Column;
        Square = cell.Square;
        Current = cell.Current;
        Possible = new List<int>(cell.Possible);
    }

    internal int Current;
    internal List<int> Possible = [];

    internal int Id;
    internal int Row;
    internal int Column;
    internal int Square;
}

internal enum CellType
{
    Row,
    Collumn,
    Square
}

internal enum ResultType
{
    Done,
    InProgress,
    ManyVariants,
    Error
}