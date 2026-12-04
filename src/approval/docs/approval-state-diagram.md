# Approval request state diagram

This is the target first-release request lifecycle from the [MI Delegation of Authority requirements](<../../MI DoA project support requirements 2026-11-29_2213.docx>). The backend now applies quote actions through state-specific handlers and persists role tasks and audit events. The current prototype does not yet resolve reporting lines through Graph; resubmission reuses the quote's saved approval-chain role codes.

```mermaid
stateDiagram-v2
    [*] --> Draft: Create or save draft

    Draft --> InReview: Submit / valid request, reviewers found
    Draft --> AwaitingApprover: Submit / valid request, no reviewers

    InReview --> InReview: Reviewer agrees / more reviewers remain
    InReview --> AwaitingApprover: Reviewer agrees / last review complete
    InReview --> SentBack: Reviewer disagrees / comment required

    SentBack --> InReview: Requester edits and resubmits / rebuild full route
    SentBack --> AwaitingApprover: Requester resubmits / no reviewers

    InReview --> Draft: Requester recalls / close open tasks
    SentBack --> Draft: Requester recalls
    AwaitingApprover --> Draft: Requester recalls / close open tasks

    Draft --> Cancelled: Requester or admin cancels / reason required
    InReview --> Cancelled: Requester or admin cancels / reason required
    SentBack --> Cancelled: Requester or admin cancels / reason required
    AwaitingApprover --> Cancelled: Requester or admin cancels / reason required

    AwaitingApprover --> Approved: Approver approves
    AwaitingApprover --> Rejected: Approver rejects / comment required

    Approved --> [*]
    Rejected --> [*]
    Cancelled --> [*]
```

Submission validation happens before the request enters review. A request below its category minimum is refused with a “no approval needed” message; missing or unroutable requests do not advance. Reviewers receive tasks one at a time, and the approver acts only after all reviews are complete. The current prototype creates tasks from the role codes already stored on the quote; when none are present, submission creates an approver task.

Every transition checks the request state, actor’s role, and configured action rules. A request transition, task changes, and successful audit record are written atomically; recall or cancellation closes open tasks. Rejected actions leave workflow state unchanged and are recorded in the audit trail. The prototype currently uses the active transition configuration; date-versioned policy selection is not implemented.

An approved request is not edited in place in the first release. A change to its total or category is a new request for the full revised amount, linked to the original reference.
