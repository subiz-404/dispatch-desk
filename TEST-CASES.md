# Manual acceptance / integration cases (not executed)
| Case | Expected |
|---|---|
| Fresh seed | #101 late first; #102 unavailable and at risk; #103 in transit |
| Assign #101 to Sara | Assigned, version increases, history records first assignment |
| Reassign #102 to Ayesha | Previous Omar and new Ayesha recorded; old occupancy released |
| Assign to unavailable Omar | API 409, no history or delivery mutation |
| Assign another job to busy Sara | API 409 |
| Reassign #103 directly through API | 409 even with available target |
| Toggle Ali unavailable | #103 remains visible and flagged; reassignment still blocked |
| Complete #103 | Delivered, no current risk, driver occupancy released |
| Two operators submit same delivery version | One succeeds, other 409; one new history event |
| Two deliveries compete for same free driver | At most one succeeds; unique index protects invariant |
| Send stale status after newer update | 409, newer state preserved |
| Open two browser tabs, update one | Other reflects change within next successful poll |
| Stop API | Last snapshot retained with warning; restart recovers automatically |
| Restart backend | Existing assignments and history persist |

For concurrency cases use two simultaneous HTTP PUT requests with the same initial snapshot, then inspect GET /api/desk and history. Reset database between independent cases as needed.
