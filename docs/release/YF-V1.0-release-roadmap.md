# YaoFinance V1.0 release roadmap

**Current gate — R2 complete with explicit limitations.** R1 accepted. See the [R2 implementation report](YF-R2-implementation-report.md) for verified scope and outstanding checks. R3 is unauthorized. Production and GitHub release remain blocked. Keep sensitive evidence private.

## Owner decisions in order

1. Immediately review S4 privately, restrict repository access as needed and decide incident response. Require separate authorization for history changes, artifact removal or external communications.
2. SQLite development and fresh SQL Server production are approved. No historical financial or receipt migration. Confirm secure operator access, private storage and CLI location.
3. R2 approved and implemented. Review the local results and manual checklist before authorizing R3. No production schema work is approved.
4. Decide whether external receipt recognition may run, how long drafts and logs may be retained, whether archived-account imports should ever be allowed, how to resolve legacy types and excess precision, and what business timezone and pause semantics apply.
5. R2 integrity fixes and dependency updates are implemented. Set recovery objectives, backup retention, maintenance window and rollback authority. Require fresh approval for production cutover, public documentation, pushes, tagging and release creation.

## YF-R2 — Single-Owner Authentication

**Dependencies.** R1 accepted, explicit R2 authorization, approved Identity store and schema scope, CLI access and private files plan. Resolve repository exposure before distributing work.

**Scope.** Implement one Identity user enforced by the database, CLI initialization and reset, sign-in, Remember Me, password change, POST logout, lockout and session invalidation. Enforce Owner authorization everywhere. Secure receipt storage and shared-file handling, preview access, log redaction and worker maintenance mode. Retain the existing financial model. Exclude registration, roles, invitations and financial user columns.

**Acceptance on isolated fixtures**

- Race two initializations and demonstrate exactly one account. No account means no financial access. No web provisioning or public recovery. Reset clears lockout, invalidates existing sessions and leaves ledger data unchanged.
- Test the complete route inventory, named handlers, old static URLs, wrong subjects and missing CSRF tokens. Demonstrate no unauthorized response data, mutations or provider calls. Verify cookie flags, expiry, logout, replay after reset, local redirects and recycle.
- Validate private receipt mapping, duplicate receipt survival, failed recognition, draft expiry and sanitized logs with a stub provider. Confirm worker and CLI separation. Review migration diff and compare finance schema and synthetic data before and after.
- Record actual test counts and remaining failures. Owner reviews evidence before R3. No hosted data changes.

## YF-R3 — Production Readiness & Deployment

**Dependencies.** R2 accepted, provider and source confirmed, fixes and package changes explicitly approved, host capabilities verified. Follow the [production runbook](YF-R1-production-readiness.md). Separate rehearsal from live deployment.

**Scope.** Recheck R2 fixes on the hosted candidate and close H1–H5. Rehearse fresh SQL Server initialization, private storage, backups, recovery, transport, operational logging and worker behavior. Use synthetic records for D1 restore rehearsal. Skip legacy transfer steps in the R1 runbook.

**Acceptance**

- Synthetic control case with opening balances 100 and 50, adjustment +5 on A, income 20 and expense 10 on A, then transfer 30 from A to B. Expect A 85, B 80, combined 165 before and after transfer, income 20 and expenses 10. Archive B and retain 165. A matching category budget of 25 leaves 15. Assets 40, investments 15 and liabilities 20 give net worth 200.
- Test archived import denial or approved exception, schedule-only account deletion, expense type integrity, precision, category case, workbook replay and failed batch rollback. Test February clipping, missed months, simultaneous processing and no duplicate postings. Track F5–F7 with explicit dispositions.
- Verify clean publish, hosted HTTPS and redirect behavior, restart persistence, private file denial, CLI recovery, sanitized diagnostics and worker timing. Demonstrate timed restore within approved objectives, zero unexplained ledger or receipt differences and rollback rehearsal.
- Present evidence and obtain explicit go/no-go before any live operation. After approved deployment record hosted checks separately from local results. Halt on failed gates and use the agreed rollback procedure.

## YF-R4 — Documentation & V1.0 Release

**Dependencies.** R3 production checks accepted, privacy review complete, no open P0/P1 and explicit publication approval.

**Scope.** Write a GitHub README with single-owner scope, supported modules and limitations, .NET setup, local configuration placeholders, context selection, safe synthetic examples, tests and troubleshooting. Keep operational credentials, real screenshots, incident details, internal runbooks and private host identifiers out of public materials. Prepare changelog, release notes, known limitations and rollback reference.

**Acceptance.** Reproduce setup on a clean clone with synthetic data. Verify all links, examples, build, actual tests and migration comparisons. Scan history and release artifacts again. Confirm the reviewed commit matches the deployed build. Record Owner sign-off and only then perform specifically authorized GitHub push, tag and V1.0 release actions. Verify published contents and retain recovery evidence privately.

**R2 handoff.** Local tests passed. Historical archive classification, host-specific controls, live provider verification and production sign-off remain open.
