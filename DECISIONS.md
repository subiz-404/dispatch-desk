# Decision note
**Questions before implementation (unanswered)**
1. What if a driver becomes sick in transit? Allow reassignment only in Assigned; keep in-transit driver and flag for manual intervention. Preserve previous/new driver and UTC change time.
2. Can drivers handle multiple jobs? Assume one active delivery per driver. Availability is separate from occupancy; completion releases occupancy but does not change availability.
3. What defines risk and lateness? Assume due within 30 minutes or unavailable assigned driver means at risk; overdue undelivered means late. Delivered items are not currently late. Confirm whether historical SLA misses are needed.

**Trade-offs:** Strict forward-only lifecycle; assignment changes Pending to Assigned. Starting transit requires an available driver; completing transit remains possible if unavailable. No automatic unassignment. A single snapshot every 10 seconds is simpler than SignalR for this volume; stale data is visibly reported. SQLite transactions, unique active-driver index and optimistic versions protect concurrent writes. Assignment history is intentionally small, not a full audit.

**Next:** Confirm emergency escalation and multi-job policy; prioritize real database concurrency integration tests and operational error handling. At thousands of deliveries, add indexed server-side filtering/paging and consider push notifications with snapshot reconciliation. Deliberately omit authentication, full audit, deployment, routing and elaborate UI to fit the exercise scope.
