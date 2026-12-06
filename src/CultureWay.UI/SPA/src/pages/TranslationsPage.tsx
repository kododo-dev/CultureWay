import { Fragment, useCallback, useMemo, useState, type MouseEvent } from 'react';
import Alert from '@mui/material/Alert';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Checkbox from '@mui/material/Checkbox';
import IconButton from '@mui/material/IconButton';
import Link from '@mui/material/Link';
import ContentCopyIcon from '@mui/icons-material/ContentCopy';
import Snackbar from '@mui/material/Snackbar';
import { alpha, type Theme } from '@mui/material/styles';
import { ConfirmDialog, EmptyState, LoadingRows, PageHeader as ShellPageHeader, SearchField, Section, StatusTag, codeSx, pageSx, useShell } from '@kododo-dev/way-shell';
import { useTranslations } from '../context/TranslationsContext.tsx';
import { useNamespace, extractNamespace, namespacePath } from '../context/NamespaceContext.tsx';
import { useI18n } from '../i18n/I18nContext.tsx';
import { useLanguageName } from '../i18n/languageName.ts';
import { ApiError, useEditorApi } from '../api/api.ts';
import type { ExpectedValueDto, TranslationDto, TranslationKeyDto } from '../api/api.model.ts';
import ActionBar from '../components/layout/ActionBar.tsx';
import PageHeader from '../components/layout/PageHeader.tsx';
import AddKeyModal from '../components/translations/AddKeyModal.tsx';
import ManageLanguagesModal from '../components/translations/ManageLanguagesModal.tsx';
import ImportExportModal from '../components/translations/ImportExportModal.tsx';
import SelectionToolbar from '../components/translations/SelectionToolbar.tsx';
import CultureFlag from '../components/translations/CultureFlag.tsx';
import { effectiveValue, inheritedHint, pairChange } from '../utils/translationEdits.ts';

type KeyClassification = 'pending' | 'resettable' | 'deletable' | 'locked';

type LocalMap = Map<string, Map<string, string>>;
type ExternalMap = Map<string, Map<string, string>>;
/** Per key and language, the value inherited from a parent language or the neutral .resx file, and where from. */
type InheritedMap = Map<string, Map<string, { value: string; from: string }>>;

function buildLocalMap(translations: TranslationDto[]): LocalMap {
  const map: LocalMap = new Map();
  for (const t of translations) {
    if (!map.has(t.key)) map.set(t.key, new Map());
    // An inherited value is not the language's own: the cell stays empty and counts as missing.
    if (!t.isInherited) map.get(t.key)!.set(t.culture, t.value);
  }
  return map;
}

function buildInheritedMap(translations: TranslationDto[]): InheritedMap {
  const map: InheritedMap = new Map();
  for (const t of translations) {
    if (t.inheritedValue === null) continue;
    if (!map.has(t.key)) map.set(t.key, new Map());
    map.get(t.key)!.set(t.culture, { value: t.inheritedValue, from: t.inheritedFrom ?? '' });
  }
  return map;
}

function buildExternalMap(translations: TranslationDto[]): ExternalMap {
  const map: ExternalMap = new Map();
  for (const t of translations) {
    if (t.hasExternalDefault && t.externalDefaultValue !== null) {
      if (!map.has(t.key)) map.set(t.key, new Map());
      map.get(t.key)!.set(t.culture, t.externalDefaultValue);
    }
  }
  return map;
}

const hasValue = (values: Map<string, string>) => [...values.values()].some(v => v.trim() !== '');

/** Per key and language, what someone else saved where a value was also edited here. */
type ConflictMap = Map<string, Map<string, string>>;

/**
 * Puts the edits made here on top of translations loaded again after a conflict. An edited value stays; where
 * someone else saved a different value of the same pair in the meantime, it stays too and the pair is marked
 * as a conflict with their value. Values not edited here take the new ones. A key waiting to be deleted or reset
 * stays so, unless someone else changed it.
 */
function mergeAfterConflict(
  fresh: LocalMap,
  original: LocalMap,
  local: LocalMap,
  pending: Set<string>,
  cultureCodes: string[],
): { local: LocalMap; conflicts: ConflictMap; pending: Set<string> } {
  const merged: LocalMap = new Map();
  const conflicts: ConflictMap = new Map();
  const stillPending = new Set<string>();
  const addConflict = (key: string, culture: string, theirs: string) => {
    if (!conflicts.has(key)) conflicts.set(key, new Map());
    conflicts.get(key)!.set(culture, theirs);
  };

  for (const key of new Set([...fresh.keys(), ...local.keys()])) {
    const f = fresh.get(key);
    const o = original.get(key);
    const l = local.get(key);
    const codes = new Set([...cultureCodes, ...(f?.keys() ?? []), ...(o?.keys() ?? []), ...(l?.keys() ?? [])]);

    if (pending.has(key)) {
      const changed = [...codes].filter(c => (f?.get(c) ?? '') !== (o?.get(c) ?? ''));
      if (changed.length === 0) {
        stillPending.add(key);
        if (l) merged.set(key, new Map(l));
      } else {
        for (const c of changed) addConflict(key, c, f?.get(c) ?? '');
        if (f) merged.set(key, new Map(f));
      }
      continue;
    }

    const values = new Map<string, string>();
    for (const c of codes) {
      const before = o?.get(c) ?? '';
      const mine = l?.get(c) ?? '';
      const theirs = f?.get(c) ?? '';
      let value = theirs;
      if (mine !== before && theirs === before) value = mine;
      else if (mine !== before && mine !== theirs) {
        value = mine;
        addConflict(key, c, theirs);
      }
      if (value !== '' || f?.has(c)) values.set(c, value);
    }
    // A key added here without a value is not in the store yet, so it is kept as it is.
    if (f || hasValue(values) || (!o && l)) merged.set(key, values);
  }

  return { local: merged, conflicts, pending: stillPending };
}

type SnackState =
  | { open: false }
  | { open: true; severity: 'success' | 'error'; messages: string[]; conflict?: boolean };

const TranslationsPage = () => {
  const { translations, cultures, loading, error, reload, hiddenCultures } = useTranslations();
  const visibleCultures = useMemo(
    () => cultures.filter(c => !hiddenCultures.has(c.code)),
    [cultures, hiddenCultures],
  );
  const { selectedNamespace } = useNamespace();
  const { t } = useI18n();
  const languageName = useLanguageName();
  const { saveTranslations } = useEditorApi();
  const [asked, setAsked] = useState<'delete' | 'reset' | null>(null);

  const [localMap, setLocalMap]         = useState<LocalMap>(new Map());
  const [keysToDelete, setKeysToDelete] = useState<Set<string>>(new Set());
  const [keysToReset, setKeysToReset]   = useState<Set<string>>(new Set());
  const [originalMap, setOriginalMap]   = useState<LocalMap>(new Map());
  const [externalMap, setExternalMap]   = useState<ExternalMap>(new Map());
  const [inheritedMap, setInheritedMap] = useState<InheritedMap>(new Map());
  const [filter, setFilter]             = useState('');
  const [onlyMissing, setOnlyMissing]   = useState(false);
  const [saving, setSaving]             = useState(false);
  const [conflicts, setConflicts]       = useState<ConflictMap>(new Map());
  // Set before the translations are loaded again after a conflict, so the edits made here are kept.
  const [mergeNextLoad, setMergeNextLoad] = useState(false);
  const [snack, setSnack]               = useState<SnackState>({ open: false });
  const [addModalOpen, setAddModalOpen] = useState(false);
  const [addLangModalOpen, setAddLangModalOpen] = useState(false);
  const [importExportOpen, setImportExportOpen] = useState(false);
  const [selectedKeys, setSelectedKeys] = useState<Set<string>>(new Set());
  const [prevTranslations, setPrevTranslations] = useState(translations);

  if (translations !== prevTranslations) {
    setPrevTranslations(translations);
    const m = buildLocalMap(translations);
    if (mergeNextLoad) {
      setMergeNextLoad(false);
      // Compared as shown: a cleared cell with a default stands for that default.
      const shownLocal: LocalMap = new Map();
      for (const [key, values] of localMap) {
        shownLocal.set(key, new Map([...values].map(([c, v]) => [c, effectiveValue(v, externalMap.get(key)?.get(c))])));
      }
      const merged = mergeAfterConflict(m, originalMap, shownLocal, new Set([...keysToDelete, ...keysToReset]), cultures.map(c => c.code));
      setLocalMap(merged.local);
      setConflicts(merged.conflicts);
      setKeysToDelete(new Set([...keysToDelete].filter(k => merged.pending.has(k))));
      setKeysToReset(new Set([...keysToReset].filter(k => merged.pending.has(k))));
    } else {
      const next = new Map(m);
      // A key added here without a value is not in the store yet, so it would vanish with the reload.
      for (const [key, values] of localMap) {
        if (!m.has(key) && !originalMap.has(key) && !hasValue(values)) next.set(key, values);
      }
      setLocalMap(next);
      setConflicts(new Map());
      setKeysToDelete(new Set());
      setKeysToReset(new Set());
    }
    setOriginalMap(new Map(m));
    setExternalMap(buildExternalMap(translations));
    setInheritedMap(buildInheritedMap(translations));
    setSelectedKeys(new Set());
  }

  const allKeys = useMemo(() => {
    const keys = new Set<string>();
    for (const k of localMap.keys()) keys.add(k);
    return [...keys].sort((a, b) => a.localeCompare(b));
  }, [localMap]);

  const namespaceLabel = selectedNamespace === null
    ? t.allNamespaces
    : selectedNamespace === ''
      ? t.rootNamespace
      : selectedNamespace;
  // In a namespace the title is its last part; the parts above it are links under the title.
  const title = selectedNamespace ? selectedNamespace.slice(selectedNamespace.lastIndexOf('.') + 1) : namespaceLabel;
  const { navigate, href, wayId } = useShell();
  const trail = selectedNamespace === null ? [] : [
    { path: namespacePath(null), label: t.allNamespaces },
    ...(selectedNamespace ? selectedNamespace.split('.').slice(0, -1).map((_, i, parts) => {
      const ns = selectedNamespace.split('.').slice(0, i + 1).join('.');
      return { path: namespacePath(ns), label: parts[i] };
    }) : []),
  ];
  const subtitle = trail.length === 0 ? undefined : trail.map((step, i) => (
    <Fragment key={step.path}>
      {i > 0 && ' / '}
      <Link
        href={href(wayId, step.path) ?? undefined}
        onClick={(e: MouseEvent) => { if (e.button === 0 && !e.metaKey && !e.ctrlKey && !e.shiftKey) { e.preventDefault(); navigate(wayId, step.path); } }}
      >
        {step.label}
      </Link>
    </Fragment>
  ));
  /** The key without the namespace on the page: in Feature, 1.Title for Feature.1.Title. */
  const shortKey = (key: string) => selectedNamespace && key.startsWith(`${selectedNamespace}.`) ? key.slice(selectedNamespace.length + 1) : key;

  /** The value a cell stands for: what is typed, or the read-only default when the cell is cleared. */
  const shownValue = useCallback(
    (key: string, culture: string) => effectiveValue(localMap.get(key)?.get(culture) ?? '', externalMap.get(key)?.get(culture)),
    [localMap, externalMap],
  );
  const isMissing = useCallback((key: string, culture: string) => !shownValue(key, culture).trim(), [shownValue]);

  const searchedKeys = useMemo(() => {
    let keys = allKeys;

    if (selectedNamespace !== null) {
      keys = keys.filter(k => {
        const ns = extractNamespace(k);
        return ns === selectedNamespace || ns.startsWith(`${selectedNamespace}.`);
      });
    }

    if (filter) {
      const lo = filter.toLowerCase();
      keys = keys.filter(k => {
        if (k.toLowerCase().includes(lo)) return true;
        const cultureMap = localMap.get(k);
        if (cultureMap) {
          for (const val of cultureMap.values()) {
            if (val.toLowerCase().includes(lo)) return true;
          }
        }
        return false;
      });
    }

    return keys;
  }, [allKeys, filter, selectedNamespace, localMap]);

  // Counted on the edits, so a filled value drops out at once; a key stays shown until the filter is changed.
  const missingKeys = useMemo(
    () => searchedKeys.filter(k => !keysToDelete.has(k) && visibleCultures.some(c => isMissing(k, c.code))),
    [searchedKeys, keysToDelete, visibleCultures, isMissing],
  );
  const missingByCulture = useMemo(
    () => new Map(visibleCultures.map(c => [c.code, searchedKeys.filter(k => !keysToDelete.has(k) && isMissing(k, c.code)).length])),
    [searchedKeys, keysToDelete, visibleCultures, isMissing],
  );
  const [shownMissing, setShownMissing] = useState<string[]>([]);
  const filteredKeys = onlyMissing ? shownMissing.filter(k => localMap.has(k)) : searchedKeys;
  const showOnlyMissing = (on: boolean) => {
    setShownMissing(on ? missingKeys : []);
    setOnlyMissing(on);
  };
  const [prevScope, setPrevScope] = useState({ filter, selectedNamespace });
  if (prevScope.filter !== filter || prevScope.selectedNamespace !== selectedNamespace) {
    setPrevScope({ filter, selectedNamespace });
    if (onlyMissing) setShownMissing(missingKeys);
  }

  const isKeyFromExternal = useCallback((key: string): boolean => {
    return externalMap.has(key);
  }, [externalMap]);

  const hasStoreOverride = useCallback((key: string): boolean => {
    const extCultures = externalMap.get(key);
    if (!extCultures) return false;
    const origCultures = originalMap.get(key);
    if (!origCultures) return false;
    for (const [culture, extVal] of extCultures.entries()) {
      const storeVal = origCultures.get(culture);
      if (storeVal !== undefined && storeVal !== extVal) return true;
    }
    return false;
  }, [externalMap, originalMap]);

  const isDirtyKey = useCallback((key: string): boolean => {
    if (keysToDelete.has(key) || keysToReset.has(key)) return true;
    const orig = originalMap.get(key);
    const curr = localMap.get(key);
    // Until it has a value there is nothing to save for a new key.
    if (!orig && curr) return hasValue(curr);
    if (orig && !curr) return true;
    for (const c of cultures) {
      if ((orig?.get(c.code) ?? '') !== shownValue(key, c.code)) return true;
    }
    return false;
  }, [keysToDelete, keysToReset, originalMap, localMap, cultures, shownValue]);

  const dirtyCount = useMemo(
    () => allKeys.filter(k => isDirtyKey(k)).length,
    [allKeys, isDirtyKey],
  );

  const classifyKey = useCallback((key: string): KeyClassification => {
    if (keysToDelete.has(key) || keysToReset.has(key)) return 'pending';
    if (isKeyFromExternal(key)) return hasStoreOverride(key) ? 'resettable' : 'locked';
    return 'deletable';
  }, [keysToDelete, keysToReset, isKeyFromExternal, hasStoreOverride]);

  const selectedArray = useMemo(() => [...selectedKeys], [selectedKeys]);
  const deletableSelected  = useMemo(() => selectedArray.filter(k => classifyKey(k) === 'deletable'),  [selectedArray, classifyKey]);
  const resettableSelected = useMemo(() => selectedArray.filter(k => classifyKey(k) === 'resettable'), [selectedArray, classifyKey]);
  const pendingSelected    = useMemo(() => selectedArray.filter(k => classifyKey(k) === 'pending'),    [selectedArray, classifyKey]);

  const allVisibleSelected = filteredKeys.length > 0 && filteredKeys.every(k => selectedKeys.has(k));
  const someVisibleSelected = filteredKeys.some(k => selectedKeys.has(k));

  const toggleSelectKey = (key: string) => {
    setSelectedKeys(prev => {
      const next = new Set(prev);
      if (next.has(key)) next.delete(key); else next.add(key);
      return next;
    });
  };

  const toggleSelectAll = () => {
    setSelectedKeys(prev => {
      const next = new Set(prev);
      if (allVisibleSelected) {
        for (const k of filteredKeys) next.delete(k);
      } else {
        for (const k of filteredKeys) next.add(k);
      }
      return next;
    });
  };

  const handleCellChange = (key: string, culture: string, value: string) => {
    setLocalMap(prev => {
      const next = new Map(prev);
      const cultureMap = new Map(next.get(key));
      cultureMap.set(culture, value);
      next.set(key, cultureMap);
      return next;
    });
    setKeysToReset(prev => { const n = new Set(prev); n.delete(key); return n; });
  };

  const handleAddKey = (key: string) => {
    if (onlyMissing) setShownMissing(prev => prev.includes(key) ? prev : [...prev, key].sort((a, b) => a.localeCompare(b)));
    setLocalMap(prev => {
      if (prev.has(key)) return prev;
      const next = new Map(prev);
      next.set(key, new Map());
      return next;
    });
  };

  const handleBulkDelete = () => {
    if (deletableSelected.length === 0) return;
    setAsked(null);
    setKeysToDelete(prev => new Set([...prev, ...deletableSelected]));
    setKeysToReset(prev => { const n = new Set(prev); for (const k of deletableSelected) n.delete(k); return n; });
    setSelectedKeys(new Set());
  };

  const handleBulkRestore = () => {
    if (pendingSelected.length === 0) return;
    setKeysToDelete(prev => { const n = new Set(prev); for (const k of pendingSelected) n.delete(k); return n; });
    setKeysToReset(prev => { const n = new Set(prev); for (const k of pendingSelected) n.delete(k); return n; });
    setSelectedKeys(new Set());
  };

  const handleBulkReset = () => {
    if (resettableSelected.length === 0) return;
    setAsked(null);
    setKeysToReset(prev => new Set([...prev, ...resettableSelected]));
    setKeysToDelete(prev => { const n = new Set(prev); for (const k of resettableSelected) n.delete(k); return n; });
    setLocalMap(prev => {
      const next = new Map(prev);
      for (const key of resettableSelected) {
        const extCultures = externalMap.get(key);
        if (extCultures) {
          const cultureMap = new Map<string, string>();
          for (const [culture, extVal] of extCultures.entries()) {
            cultureMap.set(culture, extVal);
          }
          next.set(key, cultureMap);
        }
      }
      return next;
    });
    setSelectedKeys(new Set());
  };

  const copyKey = async (key: string) => {
    try {
      await navigator.clipboard.writeText(key);
      setSnack({ open: true, severity: 'success', messages: [t.keyCopied] });
    } catch {
      setSnack({ open: true, severity: 'error', messages: [t.requestFailed] });
    }
  };

  const takeTheirs = (key: string, culture: string, theirs: string) => {
    handleCellChange(key, culture, theirs);
    setConflicts(prev => {
      const next = new Map(prev);
      const forKey = new Map(next.get(key));
      forKey.delete(culture);
      if (forKey.size === 0) next.delete(key); else next.set(key, forKey);
      return next;
    });
  };

  const handleDiscard = () => {
    setLocalMap(new Map(originalMap));
    setConflicts(new Map());
    setKeysToDelete(new Set());
    setKeysToReset(new Set());
    setSelectedKeys(new Set());
  };

  const handleSave = async () => {
    setSaving(true);
    try {
      // Only the pairs changed here are sent, each with the value shown before the change, so the server can refuse
      // to overwrite what someone else saved in the meantime. Unchanged pairs, such as .resx defaults, stay out.
      const toSave: TranslationDto[] = [];
      const toDelete: TranslationKeyDto[] = [];
      const expected: ExpectedValueDto[] = [];
      const shown = (key: string, culture: string) => originalMap.get(key)?.get(culture) ?? null;

      for (const key of allKeys) {
        if (keysToDelete.has(key) || keysToReset.has(key)) {
          for (const c of cultures) {
            toDelete.push({ key, culture: c.code });
            expected.push({ key, culture: c.code, value: shown(key, c.code) });
          }
          continue;
        }
        const current = localMap.get(key);
        for (const c of cultures) {
          const before = shown(key, c.code);
          const value = current?.get(c.code) ?? '';
          // A cleared value is removed for this language, also a blank one in the store; a default comes back.
          const change = pairChange(before, value, externalMap.get(key)?.get(c.code));
          if (change === 'none') continue;
          if (change === 'save') toSave.push({ key, culture: c.code, value, hasExternalDefault: false, externalDefaultValue: null, inheritedValue: null, inheritedFrom: null, isInherited: false });
          else toDelete.push({ key, culture: c.code });
          expected.push({ key, culture: c.code, value: before });
        }
      }

      await saveTranslations(toSave, toDelete, expected);
      setSnack({ open: true, severity: 'success', messages: [t.saved] });
      setMergeNextLoad(false);
      await reload();
    } catch (e) {
      if (e instanceof ApiError && e.status === 409) {
        // Nothing was saved: the new values come in, and the edits made here stay on top of them.
        setMergeNextLoad(true);
        await reload();
        setSnack({ open: true, severity: 'error', messages: [t.saveConflict], conflict: true });
      } else {
        const messages = e instanceof ApiError ? e.messages : [e instanceof Error ? e.message : t.requestFailed];
        setSnack({ open: true, severity: 'error', messages });
      }
    } finally {
      setSaving(false);
    }
  };

  if (loading || error) {
    return (
      <Box sx={columnSx}>
        <ShellPageHeader title={namespaceLabel} />
        <Box sx={pageSx}>
          {error
            ? <Alert severity="error" action={<Button color="inherit" size="small" onClick={() => void reload()}>{t.tryAgain}</Button>}>{t.loadError}</Alert>
            : <Section flush><LoadingRows /></Section>}
        </Box>
      </Box>
    );
  }

  const existingKeysSet = new Set(allKeys);
  const tag = (key: string) => {
    if (keysToDelete.has(key)) return <StatusTag level="error">{t.toDelete}</StatusTag>;
    if (keysToReset.has(key)) return <StatusTag level="warning">{t.toReset}</StatusTag>;
    return isDirtyKey(key) ? <StatusTag>{t.changed}</StatusTag> : null;
  };

  return (
    <Box sx={columnSx}>
      <PageHeader
        title={title}
        subtitle={subtitle}
        onAddKey={() => setAddModalOpen(true)}
        onManageLanguages={() => setAddLangModalOpen(true)}
        onImportExport={() => setImportExportOpen(true)}
      />

      <Box sx={{ ...pageSx, overflow: 'hidden', pb: { xs: 2, md: 3 }, display: 'flex', flexDirection: 'column' }}>
        <Box sx={{ mb: 2, flexShrink: 0, display: 'flex', gap: 1.5, alignItems: 'center', flexWrap: 'wrap' }}>
          <Box sx={{ flex: '0 1 420px', minWidth: 200 }}><SearchField value={filter} onChange={setFilter} label={t.searchPlaceholder} /></Box>
          {(onlyMissing || missingKeys.length > 0) && (
            <Button
              variant="outlined"
              color={onlyMissing ? 'warning' : 'inherit'}
              aria-pressed={onlyMissing}
              onClick={() => showOnlyMissing(!onlyMissing)}
              sx={onlyMissing ? theme => ({ bgcolor: alpha(theme.palette.warning.main, theme.palette.mode === 'dark' ? 0.22 : 0.14), fontWeight: 600 }) : undefined}
            >
              {t.onlyMissing}: {missingKeys.length}
            </Button>
          )}
        </Box>

        {dirtyCount > 0 && (
          <ActionBar text={`${t.unsavedChanges}: ${dirtyCount}`}>
            <Button variant="outlined" color="inherit" disabled={saving} onClick={handleDiscard}>{t.discard}</Button>
            <Button variant="contained" disabled={saving} onClick={() => void handleSave()}>{saving ? t.saving : t.save}</Button>
          </ActionBar>
        )}

        {selectedKeys.size > 0 && !saving && (
          <SelectionToolbar
            selectedCount={selectedKeys.size}
            deletableCount={deletableSelected.length}
            resettableCount={resettableSelected.length}
            restorableCount={pendingSelected.length}
            onDelete={() => setAsked('delete')}
            onReset={() => setAsked('reset')}
            onRestore={handleBulkRestore}
            onClear={() => setSelectedKeys(new Set())}
          />
        )}

        <Box component="section" sx={cardSx}>
          {filteredKeys.length === 0 ? (
            onlyMissing
              ? <EmptyState title={t.noMissing} text={t.noMissingText} action={<Button variant="outlined" color="inherit" onClick={() => showOnlyMissing(false)}>{t.showAllKeys}</Button>} />
              : filter
              ? <EmptyState title={t.nothingFound} text={t.nothingFoundText} action={<Button variant="outlined" color="inherit" onClick={() => setFilter('')}>{t.clearFilter}</Button>} />
              : <EmptyState title={t.noTranslations} text={t.noTranslationsText} action={<Button variant="contained" onClick={() => setAddModalOpen(true)}>{t.addKey}</Button>} />
          ) : (
            <Box component="table" sx={tableSx(visibleCultures.length)} aria-busy={saving}>
              <thead>
                <tr>
                  <th className="check">
                    <Checkbox
                      size="small"
                      disabled={saving}
                      checked={allVisibleSelected}
                      indeterminate={someVisibleSelected && !allVisibleSelected}
                      onChange={toggleSelectAll}
                      slotProps={{ input: { 'aria-label': t.selectAll } }}
                    />
                  </th>
                  <th scope="col">{t.key}</th>
                  {visibleCultures.map(c => (
                    <th key={c.code} scope="col">
                      <Box sx={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', columnGap: 1, rowGap: 0.5 }}>
                        <CultureFlag code={c.code} />
                        <span title={c.code}>{languageName(c.code)}</span>
                        {c.isDefault && <StatusTag>{t.defaultLanguage}</StatusTag>}
                        {(missingByCulture.get(c.code) ?? 0) > 0
                          ? <StatusTag level="warning">{t.missingShort(missingByCulture.get(c.code)!)}</StatusTag>
                          : <Box component="span" sx={{ fontSize: '0.75rem' }}>{t.complete}</Box>}
                      </Box>
                    </th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {filteredKeys.map(key => {
                  const gone = keysToDelete.has(key) || keysToReset.has(key);
                  const values = localMap.get(key);
                  const original = originalMap.get(key);
                  return (
                    <tr key={key}>
                      <td className="check">
                        <Checkbox size="small" disabled={saving} checked={selectedKeys.has(key)} onChange={() => toggleSelectKey(key)} slotProps={{ input: { 'aria-label': `${t.select}: ${key}` } }} />
                      </td>
                      <td className="key">
                        <span className={keysToDelete.has(key) ? 'gone' : undefined} title={key}>{shortKey(key)}</span>
                        {tag(key)}
                        <IconButton className="copy" size="small" aria-label={`${t.copyKey}: ${key}`} title={t.copyKey} onClick={() => void copyKey(key)}>
                          <ContentCopyIcon sx={{ fontSize: 16 }} />
                        </IconButton>
                      </td>
                      {visibleCultures.map(c => {
                        const value = values?.get(c.code) ?? '';
                        const before = original?.get(c.code) ?? '';
                        const changed = !gone && shownValue(key, c.code) !== before;
                        const missing = !gone && isMissing(key, c.code);
                        const externalDefault = externalMap.get(key)?.get(c.code);
                        // A cleared cell with a .resx default: it shows the default, which cannot be removed.
                        const cleared = !gone && externalDefault !== undefined && value.trim() === '';
                        const theirs = gone ? undefined : conflicts.get(key)?.get(c.code);
                        // A language without a value of its own shows what it falls back to, still as missing.
                        const inherited = inheritedMap.get(key)?.get(c.code);
                        const hint = gone ? undefined : inheritedHint(value, externalDefault, inherited?.value);
                        const noteId = `note-${key}-${c.code}`;
                        const hasNote = cleared || theirs !== undefined || hint !== undefined;
                        return (
                          <td key={c.code} data-name={languageName(c.code)} className={[changed && 'changed', missing && 'missing', theirs !== undefined && 'conflict'].filter(Boolean).join(' ') || undefined}>
                            <textarea
                              aria-label={`${key}, ${languageName(c.code)}`}
                              aria-describedby={hasNote ? noteId : undefined}
                              lang={c.code}
                              rows={1}
                              value={value}
                              disabled={gone}
                              readOnly={saving}
                              placeholder={cleared ? externalDefault : hint !== undefined ? hint : missing ? t.missingValue : undefined}
                              onChange={e => handleCellChange(key, c.code, e.target.value)}
                              onInput={e => {
                                const el = e.currentTarget;
                                el.style.height = 'auto';
                                el.style.height = `${el.scrollHeight}px`;
                              }}
                            />
                            {hasNote && (
                              <Box id={noteId} className="note">
                                {theirs !== undefined && (
                                  <Box>
                                    {t.conflictTheirs}: <q>{theirs || t.emptyValue}</q>
                                    {theirs !== value && (
                                      <> <Link component="button" type="button" disabled={saving} onClick={() => takeTheirs(key, c.code, theirs)}>{t.useTheirs}</Link></>
                                    )}
                                  </Box>
                                )}
                                {hint !== undefined && (
                                  <Box>
                                    {t.inheritedFrom(inherited!.from ? languageName(inherited!.from) : t.neutralFile)}{' '}
                                    <Link component="button" type="button" disabled={saving} onClick={() => handleCellChange(key, c.code, hint)}>{t.useInherited}</Link>
                                  </Box>
                                )}
                                {cleared && (before !== externalDefault
                                  ? <Box>{t.clearedRestoresDefault}</Box>
                                  : (
                                    <Box>
                                      {t.defaultCannotBeCleared}{' '}
                                      <Link component="button" type="button" disabled={saving} onClick={() => handleCellChange(key, c.code, externalDefault)}>{t.restoreDefault}</Link>
                                    </Box>
                                  ))}
                              </Box>
                            )}
                          </td>
                        );
                      })}
                    </tr>
                  );
                })}
              </tbody>
            </Box>
          )}
        </Box>
      </Box>

      <ConfirmDialog
        open={asked === 'delete'}
        title={`${t.deleteSelected} (${deletableSelected.length})`}
        confirm={t.deleteSelected}
        danger
        onConfirm={handleBulkDelete}
        onClose={() => setAsked(null)}
      >
        {t.confirmDeleteSelected}
      </ConfirmDialog>
      <ConfirmDialog
        open={asked === 'reset'}
        title={`${t.resetSelected} (${resettableSelected.length})`}
        confirm={t.resetSelected}
        onConfirm={handleBulkReset}
        onClose={() => setAsked(null)}
      >
        {t.confirmResetSelected}
      </ConfirmDialog>

      <AddKeyModal
        open={addModalOpen}
        existingKeys={existingKeysSet}
        onAdd={handleAddKey}
        onClose={() => setAddModalOpen(false)}
      />

      <ManageLanguagesModal
        open={addLangModalOpen}
        cultures={cultures}
        hasUnsavedChanges={dirtyCount > 0}
        onChanged={() => void reload()}
        onClose={() => setAddLangModalOpen(false)}
      />

      <ImportExportModal
        open={importExportOpen}
        cultures={cultures}
        selectedNamespace={selectedNamespace}
        namespaceLabel={namespaceLabel}
        hasUnsavedChanges={dirtyCount > 0}
        onImported={(added, updated) => {
          void reload();
          setSnack({
            open: true,
            severity: 'success',
            messages: [`${t.importDone}: ${added} ${t.summaryNew}, ${updated} ${t.summaryChanged}`],
          });
        }}
        onCulturesChanged={() => void reload()}
        onClose={() => setImportExportOpen(false)}
      />

      <Snackbar
        open={snack.open}
        autoHideDuration={snack.open && snack.conflict ? null : snack.open && snack.severity === 'success' ? 3000 : 8000}
        onClose={() => setSnack({ open: false })}
        anchorOrigin={{ vertical: 'bottom', horizontal: 'right' }}
      >
        {snack.open ? (
          <Alert
            severity={snack.severity}
            onClose={() => setSnack({ open: false })}
            sx={{ width: '100%', maxWidth: 480 }}
          >
            {snack.severity === 'success' || snack.conflict
              ? snack.messages[0]
              : (
                <Box>
                  {t.errors}:
                  <ul style={{ margin: '4px 0 0', paddingLeft: 16 }}>
                    {snack.messages.map((m, i) => <li key={i}>{m}</li>)}
                  </ul>
                </Box>
              )
            }
          </Alert>
        ) : undefined}
      </Snackbar>
    </Box>
  );
};

const columnSx = { display: 'flex', flexDirection: 'column', height: '100%', minHeight: 0 };

/** A card that scrolls inside, so the names of the languages stay in view. */
const cardSx = {
  containerType: 'inline-size', minHeight: 0, overflow: 'auto', border: 1, borderColor: 'divider', borderRadius: '10px', bgcolor: 'background.paper', flex: '0 1 auto',
};

/** Styled as a whole: there can be thousands of cells. On a narrow screen the languages of a key are below one another. */
const tableSx = (languages: number) => (theme: Theme) => ({
  borderCollapse: 'separate', borderSpacing: 0, width: '100%', fontSize: '0.875rem',
  '& th, & td': { textAlign: 'left', verticalAlign: 'top', px: 1, py: 0.75, borderBottom: `1px solid ${theme.palette.divider}`, fontWeight: 400 },
  '& tbody tr:last-of-type td': { borderBottom: 0 },
  '& th': { position: 'sticky', top: 0, zIndex: 2, bgcolor: 'background.paper', color: 'text.secondary', fontSize: '0.8125rem', fontWeight: 500, py: 1 },
  '& th.check, & td.check': { width: 44, px: 0.5, py: 0.25 },
  '& th.check': { verticalAlign: 'middle' },
  '& td.key': { ...codeSx, pt: 1.5, overflowWrap: 'anywhere', '& > span + span': { ml: 1, fontFamily: theme.typography.fontFamily, verticalAlign: 'middle' } },
  '& .gone': { textDecoration: 'line-through', color: 'error.main' },
  '& td.missing': { bgcolor: alpha(theme.palette.warning.main, theme.palette.mode === 'dark' ? 0.22 : 0.14), '& textarea::placeholder': { color: theme.palette.warning.main, fontStyle: 'italic', opacity: 1 } },
  '& td.key .copy': { ml: 0.5, mt: -0.5, color: 'text.secondary' },
  '@media (hover: hover)': { '& td.key .copy': { opacity: 0 }, '& tr:hover td.key .copy, & td.key .copy:focus-visible': { opacity: 1 } },
  '& td.changed': { bgcolor: alpha(theme.palette.warning.main, theme.palette.mode === 'dark' ? 0.16 : 0.1) },
  '& td.conflict': { bgcolor: alpha(theme.palette.error.main, theme.palette.mode === 'dark' ? 0.2 : 0.1) },
  '& .note': { px: 1, pt: 0.5, fontSize: '0.8125rem', color: 'text.secondary', overflowWrap: 'anywhere', '& q': { color: 'text.primary' }, '& button': { fontSize: 'inherit', verticalAlign: 'baseline' } },
  '& td.conflict .note': { color: 'text.primary' },
  '& textarea': {
    display: 'block', width: '100%', boxSizing: 'border-box', minHeight: 32, p: '6px 8px', border: '1px solid transparent', borderRadius: '8px',
    font: 'inherit', lineHeight: 1.4, color: 'text.primary', background: 'transparent', resize: 'none', overflow: 'hidden', fieldSizing: 'content',
    '&:hover:not(:disabled)': { borderColor: theme.palette.divider },
    '&:focus': { outline: 'none', borderColor: theme.palette.primary.main, boxShadow: `0 0 0 1px ${theme.palette.primary.main}` },
    '&:disabled': { color: theme.palette.text.disabled },
  },
  '@container (min-width: 640px)': { tableLayout: 'fixed', minWidth: 44 + 220 + languages * 200 },
  '@container (max-width: 639.95px)': {
    display: 'block',
    '& thead': { display: 'none' },
    '& tbody': { display: 'block' },
    '& tr': { display: 'grid', gridTemplateColumns: '44px minmax(0, 1fr)', py: 1, borderBottom: `1px solid ${theme.palette.divider}` },
    '& td': { border: 0, gridColumn: '2' },
    '& td.check': { gridColumn: '1', gridRow: '1' },
    '& td[data-name]::before': { content: 'attr(data-name)', display: 'block', px: 1, color: 'text.secondary', fontSize: '0.8125rem' },
    '& textarea': { borderColor: theme.palette.divider },
  },
});

export default TranslationsPage;
