```mermaid
classDiagram
direction LR

class Customer {
  +int Id
  +string FirstName
  +string LastName
  +string Email
  +string? PhoneNumber
  +string? Company
  +string? Address
  +string? City
  +string? PostalCode
  +string? Country
  +string? UserId
  +DateTime CreatedAt
  +DateTime? UpdatedAt
  +string FullName
}

class Event {
  +int Id
  +string Name
  +DateTime StartDate
  +DateTime EndDate
  +string Location
  +string? Description
  +EventStatus Status
  +string? ContactPerson
  +string? ContactPhone
  +string? ContactEmail
  +bool NotificationSent
  +int RequiredStaffCount
  +DateTime CreatedAt
  +DateTime? UpdatedAt
  +int? CustomerId
  +bool CancellationRequested
  +DateTime? CancellationRequestedAt
  +string? CancellationReason
}

class Shift {
  +int Id
  +int EventId
  +string Name
  +DateTime StartTime
  +DateTime EndTime
  +int RequiredStaff
  +string? Description
  +ShiftStatus Status
  +DateTime CreatedAt
  +DateTime? UpdatedAt
}

class Staff {
  +int Id
  +string FirstName
  +string LastName
  +string Email
  +string? Phone
  +string? CertificationLevel
  +DateTime? CertificationExpiry
  +bool IsActive
  +DateTime CreatedAt
  +DateTime? UpdatedAt
  +string FullName
}

class StaffAssignment {
  +int Id
  +int ShiftId
  +int StaffId
  +StaffRole Role
  +AssignmentStatus Status
  +string? Notes
  +DateTime AssignedAt
  +DateTime? UpdatedAt
}

class EventStatus {
  <<enumeration>>
  Requested
  Planned
  Confirmed
  Active
  Completed
  SendInvoice
  Cancelled
}

class ShiftStatus {
  <<enumeration>>
  Open
  Full
  InProgress
  Completed
  Cancelled
}

class AssignmentStatus {
  <<enumeration>>
  Assigned
  Confirmed
  CheckedIn
  CheckedOut
  NoShow
  Cancelled
}

class StaffRole {
  <<enumeration>>
  LOTUS
  Coordinator
}

class DomainException {
  +DomainException()
  +DomainException(string? message)
  +DomainException(string? message, Exception? innerException)
}

Customer "1" --> "0..*" Event : creates
Event "1" --> "0..*" Shift : contains
Shift "1" --> "0..*" StaffAssignment : has
Staff "1" --> "0..*" StaffAssignment : assigned to

Event --> EventStatus
Shift --> ShiftStatus
StaffAssignment --> AssignmentStatus
StaffAssignment --> StaffRole
DomainException --|> Exception
```