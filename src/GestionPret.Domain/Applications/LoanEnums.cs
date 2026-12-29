namespace GestionPret.Domain.Applications;

public enum LoanStatus
{
    Draft,
    Submitted,
    UnderReview,
    PendingApproval,
    Approved,
    Refused,
    Withdrawn,
}

public enum LoanAction
{
    Submit,
    Withdraw,
    StartReview,
    Recommend,
    Approve,
    Refuse,
    ReturnToAnalyst,
}

public enum LoanProduct
{
    Personal,
    Auto,
    Renovation,
}

public enum EmploymentStatus
{
    Permanent,
    Contract,
    SelfEmployed,
    Retired,
    Unemployed,
}
