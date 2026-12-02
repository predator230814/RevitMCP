using System.Globalization;

namespace BimIt.Revit.Addin.CSharpQuery;

internal sealed class CSharpQueryBudget
{
    private int _charges;

    public CSharpQueryBudget(int limit)
    {
        Limit = limit;
    }

    public int Limit { get; }

    public int Used => _charges;

    public void Charge()
    {
        _charges++;
        if (_charges > Limit)
        {
            throw new CSharpQueryBudgetExceededException(Limit);
        }
    }
}

internal sealed class CSharpQueryBudgetExceededException : Exception
{
    public CSharpQueryBudgetExceededException(int limit)
        : base("The generated code exceeded the loop budget of " + limit.ToString(CultureInfo.InvariantCulture) + " iterations.")
    {
        Limit = limit;
    }

    public int Limit { get; }
}
