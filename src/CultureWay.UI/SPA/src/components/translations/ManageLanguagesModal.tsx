import { useState } from 'react';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Dialog from '@mui/material/Dialog';
import DialogActions from '@mui/material/DialogActions';
import DialogContent from '@mui/material/DialogContent';
import DialogTitle from '@mui/material/DialogTitle';
import IconButton from '@mui/material/IconButton';
import TextField from '@mui/material/TextField';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import DeleteIcon from '@mui/icons-material/DeleteOutlined';
import VisibilityIcon from '@mui/icons-material/VisibilityOutlined';
import VisibilityOffIcon from '@mui/icons-material/VisibilityOffOutlined';
import { ConfirmDialog, StatusTag } from '@kododo-dev/way-shell';
import { useTranslations } from '../../context/TranslationsContext.tsx';
import { useEditorSettings } from '../../context/EditorSettingsContext.tsx';
import { useI18n } from '../../i18n/I18nContext.tsx';
import { useEditorApi } from '../../api/api.ts';
import type { CultureDto } from '../../api/api.model.ts';
import { useLanguageName } from '../../i18n/languageName.ts';
import CultureFlag from './CultureFlag.tsx';

interface ManageLanguagesModalProps {
  open: boolean;
  cultures: CultureDto[];
  /** Changing the languages loads the translations again, which would drop the edits on the page. */
  hasUnsavedChanges: boolean;
  onChanged: () => void;
  onClose: () => void;
}

export default function ManageLanguagesModal({ open, cultures, hasUnsavedChanges, onChanged, onClose }: ManageLanguagesModalProps) {
  const { addCulture, deleteCulture, setDefaultCulture } = useEditorApi();
  const { t } = useI18n();
  const { hiddenCultures, toggleCultureVisibility } = useTranslations();
  const { canManageCultures } = useEditorSettings();
  const languageName = useLanguageName();

  const [code, setCode] = useState('');
  const [busy, setBusy] = useState(false);
  const locked = busy || hasUnsavedChanges;
  const [addError, setAddError] = useState<string | null>(null);
  const [rowError, setRowError] = useState<string | null>(null);
  const [deleting, setDeleting] = useState<string | null>(null);
  const [typed, setTyped] = useState('');
  const [prevOpen, setPrevOpen] = useState(open);

  if (open !== prevOpen) {
    setPrevOpen(open);
    if (open) {
      setCode('');
      setAddError(null);
      setRowError(null);
    }
  }

  const trimmed = code.trim();
  const isDuplicate = cultures.some(c => c.code.toLowerCase() === trimmed.toLowerCase());
  const isValid = trimmed.length > 0 && !isDuplicate;

  const run = async (action: () => Promise<unknown>, setError: (message: string | null) => void) => {
    setBusy(true);
    setError(null);
    try {
      await action();
      onChanged();
      return true;
    } catch (e) {
      setError(e instanceof Error && e.message ? e.message : t.requestFailed);
      return false;
    } finally {
      setBusy(false);
    }
  };

  const add = async () => {
    if (isValid && !locked && await run(() => addCulture(trimmed), setAddError)) setCode('');
  };

  const remove = async () => {
    const culture = deleting!;
    setDeleting(null);
    await run(() => deleteCulture(culture), setRowError);
  };

  return (
    <>
      <Dialog open={open} onClose={onClose} maxWidth="sm" fullWidth>
        <DialogTitle sx={{ fontSize: '1.125rem', fontWeight: 600 }}>{t.manageLanguages}</DialogTitle>
        <DialogContent sx={{ display: 'flex', flexDirection: 'column', gap: 2 }}>
          {canManageCultures && hasUnsavedChanges && <Alert severity="warning">{t.languagesSaveFirst}</Alert>}
          {rowError && <Alert severity="error">{rowError}</Alert>}
          <Box sx={{ border: 1, borderColor: 'divider', borderRadius: '10px' }}>
            {cultures.map(c => {
              const hidden = hiddenCultures.has(c.code);
              return (
                <Box
                  key={c.code}
                  sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 1, px: 2, py: 1, minHeight: 56, '&:not(:last-of-type)': { borderBottom: 1, borderColor: 'divider' } }}
                >
                  <CultureFlag code={c.code} size={14} />
                  <Box sx={{ flex: '1 1 120px', minWidth: 0 }}>
                    <Typography sx={{ fontSize: '0.9rem', fontWeight: 500 }}>{languageName(c.code)}</Typography>
                    <Typography color="textSecondary" sx={{ fontSize: '0.8125rem' }}>{c.code}</Typography>
                  </Box>
                  {c.isDefault
                    ? <StatusTag>{t.defaultLanguage}</StatusTag>
                    : canManageCultures && <Button size="small" variant="outlined" color="inherit" disabled={locked} onClick={() => void run(() => setDefaultCulture(c.code), setRowError)}>{t.setAsDefault}</Button>}
                  <Tooltip title={hidden ? t.showLanguage : t.hideLanguage}>
                    <IconButton aria-label={`${hidden ? t.showLanguage : t.hideLanguage}: ${c.code}`} onClick={() => toggleCultureVisibility(c.code)}>
                      {hidden ? <VisibilityOffIcon fontSize="small" /> : <VisibilityIcon fontSize="small" />}
                    </IconButton>
                  </Tooltip>
                  {canManageCultures && (
                    <Tooltip title={c.isDefault ? t.defaultCannotBeDeleted : t.deleteLanguage}>
                      <span>
                        <IconButton aria-label={`${t.deleteLanguage}: ${c.code}`} disabled={c.isDefault || locked} onClick={() => { setTyped(''); setDeleting(c.code); }}>
                          <DeleteIcon fontSize="small" />
                        </IconButton>
                      </span>
                    </Tooltip>
                  )}
                </Box>
              );
            })}
          </Box>

          {canManageCultures && (
            <Box sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'flex-start', gap: 1, pt: 1 }}>
              <TextField
                label={t.cultureCodeLabel}
                placeholder={t.cultureCodePlaceholder}
                value={code}
                onChange={e => { setCode(e.target.value); setAddError(null); }}
                onKeyDown={e => { if (e.key === 'Enter') void add(); }}
                error={isDuplicate || addError !== null}
                helperText={isDuplicate ? t.duplicateLanguage : addError ?? undefined}
                sx={{ flex: '1 1 200px' }}
              />
              <Button onClick={() => void add()} disabled={!isValid || locked} variant="contained">{t.addLanguage}</Button>
            </Box>
          )}
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5 }}>
          <Button variant="outlined" color="inherit" onClick={onClose}>{t.close}</Button>
        </DialogActions>
      </Dialog>

      <ConfirmDialog
        open={deleting !== null}
        title={t.deleteLanguage}
        confirm={t.deleteLanguage}
        danger
        disabled={typed.trim().toLowerCase() !== deleting?.toLowerCase()}
        onConfirm={() => void remove()}
        onClose={() => setDeleting(null)}
      >
        <Typography sx={{ mb: 2, fontSize: '0.9rem' }}>{t.confirmDeleteLanguage}</Typography>
        <TextField autoFocus fullWidth label={`${t.typeToConfirm}: ${deleting ?? ''}`} value={typed} onChange={e => setTyped(e.target.value)} />
      </ConfirmDialog>
    </>
  );
}
