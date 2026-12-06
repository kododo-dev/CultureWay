import type { ReactNode } from 'react';
import Box from '@mui/material/Box';
import Typography from '@mui/material/Typography';

/** A bar with what can be done now, e.g. with the selected keys. */
export default function ActionBar({ text, children }: { text: string; children: ReactNode }) {
  return (
    <Box
      role="region"
      aria-label={text}
      sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 1, px: 2, py: 1, mb: 2, border: 1, borderColor: 'divider', borderRadius: '10px', bgcolor: 'background.paper' }}
    >
      <Typography sx={{ flex: { xs: '1 1 100%', sm: '1 1 160px' }, fontSize: '0.875rem', fontWeight: 500 }}>{text}</Typography>
      {children}
    </Box>
  );
}
