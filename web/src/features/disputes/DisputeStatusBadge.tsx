import { Badge } from '../../components/ui/Badge';
import type { DisputeStatus } from '../../lib/api/types';
import { disputeStatusMeta } from './disputeStatus';

export function DisputeStatusBadge({ status }: { status: DisputeStatus }) {
  const meta = disputeStatusMeta[status];
  return (
    <Badge tone={meta.tone} dot>
      {meta.label}
    </Badge>
  );
}
