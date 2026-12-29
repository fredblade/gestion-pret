namespace GestionPret.Domain.Scoring;

public static class LoanMath
{
    /// <summary>Fixed-rate amortised monthly payment, rounded to the cent.</summary>
    public static decimal MonthlyPayment(decimal principal, decimal annualRate, int months)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(months);
        if (annualRate == 0)
        {
            return Math.Round(principal / months, 2);
        }

        var monthlyRate = (double)annualRate / 12;
        var payment = (double)principal * monthlyRate / (1 - Math.Pow(1 + monthlyRate, -months));
        return Math.Round((decimal)payment, 2);
    }
}
