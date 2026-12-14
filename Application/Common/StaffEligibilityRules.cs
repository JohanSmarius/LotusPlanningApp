using Entities;

namespace Application.Common;

/// <summary>
/// Contains business rules for determining whether a staff member can be assigned to a shift.
/// </summary>
public static class StaffEligibilityRules
{
    /// <summary>
    /// Checks whether the staff member has a certification expiry date strictly after the assignment date.
    /// </summary>
    /// <param name="staff">The staff member to validate.</param>
    /// <param name="assignmentStart">The shift start date and time.</param>
    /// <returns><c>true</c> when certification expiry is after the assignment date; otherwise <c>false</c>.</returns>
    public static bool HasValidCertificationForAssignment(Staff staff, DateTime assignmentStart)
    {
        return staff.CertificationExpiry.HasValue &&
               staff.CertificationExpiry.Value.Date > assignmentStart.Date;
    }
}
