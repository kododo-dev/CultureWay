import Button from '@mui/material/Button';
import IconButton from '@mui/material/IconButton';
import Tooltip from '@mui/material/Tooltip';
import CloseIcon from '@mui/icons-material/Close';
import ActionBar from '../layout/ActionBar.tsx';
import { useI18n } from '../../i18n/I18nContext.tsx';

interface SelectionToolbarProps {
  selectedCount: number;
  deletableCount: number;
  resettableCount: number;
  restorableCount: number;
  onDelete: () => void;
  onReset: () => void;
  onRestore: () => void;
  onClear: () => void;
}

/** Only what can be done with at least one of the selected keys. */
export default function SelectionToolbar(p: SelectionToolbarProps) {
  const { t } = useI18n();
  return (
    <ActionBar text={`${t.selected}: ${p.selectedCount}`}>
      {p.restorableCount > 0 && <Button variant="outlined" color="inherit" onClick={p.onRestore}>{t.restoreSelected} ({p.restorableCount})</Button>}
      {p.resettableCount > 0 && <Button variant="outlined" color="inherit" onClick={p.onReset}>{t.resetSelected} ({p.resettableCount})</Button>}
      {p.deletableCount > 0 && <Button variant="outlined" color="error" onClick={p.onDelete}>{t.deleteSelected} ({p.deletableCount})</Button>}
      <Tooltip title={t.clearSelection}>
        <IconButton aria-label={t.clearSelection} onClick={p.onClear}><CloseIcon fontSize="small" /></IconButton>
      </Tooltip>
    </ActionBar>
  );
}
