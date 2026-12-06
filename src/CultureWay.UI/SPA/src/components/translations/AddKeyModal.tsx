import { useState } from 'react';
import Dialog from '@mui/material/Dialog';
import DialogTitle from '@mui/material/DialogTitle';
import DialogContent from '@mui/material/DialogContent';
import DialogActions from '@mui/material/DialogActions';
import Button from '@mui/material/Button';
import TextField from '@mui/material/TextField';
import { codeSx } from '@kododo-dev/way-shell';
import { useI18n } from '../../i18n/I18nContext.tsx';
import { useNamespace, extractNamespace } from '../../context/NamespaceContext.tsx';

interface AddKeyModalProps {
  open: boolean;
  existingKeys: Set<string>;
  onAdd: (key: string) => void;
  onClose: () => void;
}

/** The part of `currentKey` after `currentNs`, or after the last dot when it does not start with it. */
function leafOf(currentKey: string, currentNs: string): string {
  if (currentNs && currentKey.startsWith(`${currentNs}.`)) return currentKey.slice(currentNs.length + 1);
  const i = currentKey.lastIndexOf('.');
  return i >= 0 ? currentKey.slice(i + 1) : currentKey;
}

const AddKeyModal = ({ open, existingKeys, onAdd, onClose }: AddKeyModalProps) => {
  const { t } = useI18n();
  const { namespacePaths, selectedNamespace } = useNamespace();

  const [key, setKey] = useState('');
  const [prevOpen, setPrevOpen] = useState(open);

  if (open !== prevOpen) {
    setPrevOpen(open);
    if (open) setKey(selectedNamespace ? `${selectedNamespace}.` : '');
  }

  const ns = extractNamespace(key);
  const trimmedKey = key.trim();
  const isDuplicate = trimmedKey.length > 0 && existingKeys.has(trimmedKey);
  const parts = trimmedKey.split('.');
  // A trailing dot is what the namespace field leaves, so it only blocks adding; an empty part inside is an error.
  const hasEmptyPart = parts.slice(0, -1).some(p => p === '');
  const isValid = trimmedKey.length > 0 && !isDuplicate && !hasEmptyPart && parts[parts.length - 1] !== '';
  const isNewNamespace = ns !== '' && !namespacePaths.includes(ns);

  const handleNamespaceChange = (newNs: string) => {
    const leaf = leafOf(key, ns);
    setKey(newNs ? `${newNs}.${leaf}` : leaf);
  };

  const handleAdd = () => {
    if (!isValid) return;
    onAdd(trimmedKey);
    onClose();
  };

  return (
    <Dialog
      open={open}
      onClose={onClose}
      maxWidth="sm"
      fullWidth
    >
      <DialogTitle sx={{ fontSize: '1.125rem', fontWeight: 600 }}>
        {t.addKey}
      </DialogTitle>

      <DialogContent sx={{ pt: '8px !important', display: 'flex', flexDirection: 'column', gap: 2 }}>
        <TextField
          label={t.namespaceLabel}
          placeholder={t.namespacePlaceholder}
          value={ns}
          onChange={e => handleNamespaceChange(e.target.value)}
          size="small"
          helperText={isNewNamespace ? t.namespaceWillBeCreated : undefined}
          slotProps={{ htmlInput: { list: 'namespace-suggestions' } }}
        />
        <datalist id="namespace-suggestions">
          {namespacePaths.map(path => <option key={path} value={path} />)}
        </datalist>

        <TextField
          label={t.newKeyLabel}
          placeholder={t.newKeyPlaceholder}
          value={key}
          onChange={e => setKey(e.target.value)}
          onKeyDown={e => { if (e.key === 'Enter') handleAdd(); }}
          size="small"
          autoFocus
          error={isDuplicate || hasEmptyPart}
          helperText={isDuplicate ? t.duplicateKey : hasEmptyPart ? t.emptyKeyPart : undefined}
          slotProps={{ htmlInput: { sx: codeSx } }}
        />
      </DialogContent>

      <DialogActions sx={{ px: 3, pb: 2.5 }}>
        <Button variant="outlined" color="inherit" onClick={onClose}>
          {t.cancel}
        </Button>
        <Button
          onClick={handleAdd}
          disabled={!isValid}
          variant="contained"
        >
          {t.addKey}
        </Button>
      </DialogActions>
    </Dialog>
  );
};

export default AddKeyModal;
