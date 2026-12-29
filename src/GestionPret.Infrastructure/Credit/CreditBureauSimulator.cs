using System.Security.Cryptography;
using System.Text;
using GestionPret.Domain.Applications;

namespace GestionPret.Infrastructure.Credit;

public interface ICreditBureau
{
    CreditReport GetReport(Guid applicantId);
}

/// <summary>
/// Stand-in for an external credit bureau. It derives stable synthetic values from the applicant
/// id; a real integration would replace this class only.
/// </summary>
public sealed class CreditBureauSimulator : ICreditBureau
{
    public CreditReport GetReport(Guid applicantId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(applicantId.ToString("N")));
        var score = 600 + (((hash[0] << 8) | hash[1]) % 251); // 600 to 850
        var latePayments = hash[2] < 180 ? 0 : hash[2] < 230 ? 1 : hash[2] % 5;
        return new CreditReport(score, latePayments);
    }
}
