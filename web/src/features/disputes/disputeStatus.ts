import type { Tone } from '../../components/ui/Badge';
import type { DisputeActor, DisputeStatus } from '../../lib/api/types';

export const disputeStatusMeta: Record<DisputeStatus, { label: string; tone: Tone; description: string }> = {
  Submitted: { label: 'Submitted', tone: 'info', description: 'We have received your dispute.' },
  UnderReview: {
    label: 'Under review',
    tone: 'warning',
    description: 'A disputes analyst is reviewing your claim.',
  },
  Resolved: { label: 'Resolved', tone: 'success', description: 'Resolved in your favour and refunded.' },
  Rejected: { label: 'Declined', tone: 'danger', description: 'The dispute was not upheld.' },
  Withdrawn: { label: 'Withdrawn', tone: 'neutral', description: 'You withdrew this dispute.' },
};

export const actorLabel: Record<DisputeActor, string> = {
  Customer: 'You',
  DisputesTeam: 'Disputes team',
  System: 'System',
};
