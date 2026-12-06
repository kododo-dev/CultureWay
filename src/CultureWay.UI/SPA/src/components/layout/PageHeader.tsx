import { useState, type ReactNode } from 'react';
import Button from '@mui/material/Button';
import IconButton from '@mui/material/IconButton';
import Menu from '@mui/material/Menu';
import MenuItem from '@mui/material/MenuItem';
import useMediaQuery from '@mui/material/useMediaQuery';
import AddIcon from '@mui/icons-material/Add';
import MoreVertIcon from '@mui/icons-material/MoreVert';
import { PageHeader as ShellPageHeader } from '@kododo-dev/way-shell';
import { useI18n } from '../../i18n/I18nContext.tsx';

interface PageHeaderProps {
  title: string;
  subtitle?: ReactNode;
  onAddKey: () => void;
  onManageLanguages: () => void;
  onImportExport: () => void;
}

/** The actions are buttons; on a phone a menu. */
export default function PageHeader({ title, subtitle, onAddKey, onManageLanguages, onImportExport }: PageHeaderProps) {
  const { t } = useI18n();
  const narrow = useMediaQuery('(max-width: 899.95px)');
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const actions = [
    { label: t.importExport, run: onImportExport },
    { label: t.manageLanguages, run: onManageLanguages },
    { label: t.addKey, run: onAddKey },
  ];

  return (
    <ShellPageHeader title={title} subtitle={subtitle}>
      {narrow ? (
        <>
          <IconButton aria-label={t.more} aria-haspopup="menu" onClick={e => setAnchor(e.currentTarget)}><MoreVertIcon /></IconButton>
          <Menu anchorEl={anchor} open={!!anchor} onClose={() => setAnchor(null)}>
            {actions.map(a => <MenuItem key={a.label} onClick={() => { setAnchor(null); a.run(); }}>{a.label}</MenuItem>)}
          </Menu>
        </>
      ) : actions.map(a => (
        <Button key={a.label} variant="outlined" color="inherit" startIcon={a.run === onAddKey ? <AddIcon /> : undefined} onClick={a.run}>{a.label}</Button>
      ))}
    </ShellPageHeader>
  );
}
