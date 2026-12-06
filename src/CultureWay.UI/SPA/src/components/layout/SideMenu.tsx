import { useState } from 'react';
import Box from '@mui/material/Box';
import IconButton from '@mui/material/IconButton';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import { alpha } from '@mui/material/styles';
import ChevronRightIcon from '@mui/icons-material/ChevronRight';
import UnfoldLessIcon from '@mui/icons-material/UnfoldLess';
import { WayMenu, WayMenuItem } from '@kododo-dev/way-shell';
import { useI18n } from '../../i18n/I18nContext.tsx';
import { namespacePath, useNamespace, type NamespaceCount, type NamespaceNode } from '../../context/NamespaceContext.tsx';

/** The namespaces above the given one and the namespace itself: A, A.B for A.B. */
function wayTo(ns: string | null): string[] {
  if (!ns) return [];
  const parts = ns.split('.');
  return parts.map((_, i) => parts.slice(0, i + 1).join('.'));
}

// For screen readers only. Placed in its own box, so it can't widen the menu and make it scroll sideways.
const hiddenSx = { position: 'absolute', top: 0, left: 0, width: '1px', height: '1px', m: '-1px', p: 0, border: 0, overflow: 'hidden', clip: 'rect(0 0 0 0)', whiteSpace: 'nowrap' } as const;

/** The number of keys and, when some lack a translation, how many. Screen readers get both as words. */
function Counts({ count }: { count?: NamespaceCount }) {
  const { t } = useI18n();
  if (!count) return null;
  const words = [t.keyCount(count.keys), count.missing > 0 ? t.missingCount(count.missing) : null].filter(Boolean).join(', ');
  return (
    <Box component="span" title={words} sx={{ position: 'relative', display: 'flex', alignItems: 'center', gap: 0.75, ml: 1, flexShrink: 0 }}>
      <Box component="span" sx={hiddenSx}>, {words}</Box>
      {count.missing > 0 && (
        <Box component="span" aria-hidden="true"
          sx={theme => ({ fontSize: '0.75rem', fontWeight: 600, px: 0.875, borderRadius: '10px', lineHeight: '18px',
            bgcolor: alpha(theme.palette.warning.main, theme.palette.mode === 'dark' ? 0.22 : 0.14), color: 'warning.main' })}>
          {count.missing}
        </Box>
      )}
      <Box component="span" aria-hidden="true" sx={{ fontSize: '0.75rem', color: 'text.secondary', fontVariantNumeric: 'tabular-nums' }}>
        {count.keys}
      </Box>
    </Box>
  );
}

// The editor's items in the shell's side menu: all keys and the namespace tree. Only the way to the namespace on the
// page is open at first.
export default function SideMenu() {
  const { t } = useI18n();
  const { namespaceTree, counts, hasRootKeys, selectedNamespace } = useNamespace();
  const [open, setOpen] = useState<Set<string>>(() => new Set(wayTo(selectedNamespace)));
  const [seen, setSeen] = useState(selectedNamespace);
  if (seen !== selectedNamespace) {
    setSeen(selectedNamespace);
    const add = wayTo(selectedNamespace).filter(p => !open.has(p));
    if (add.length > 0) setOpen(new Set([...open, ...add]));
  }

  const toggle = (p: string) => setOpen(prev => {
    const next = new Set(prev);
    if (next.has(p)) next.delete(p); else next.add(p);
    return next;
  });

  const renderNodes = (nodes: NamespaceNode[], depth: number) => nodes.map(node => {
    const isOpen = open.has(node.path);
    const kids = node.children.length > 0;
    return (
      <Box key={node.path} component="li" sx={{ listStyle: 'none' }}>
        <Box sx={{ display: 'flex', alignItems: 'center', pl: depth * 2, '--way-menu-indent': '4px' }}>
          {kids ? (
            <IconButton
              size="small"
              aria-label={`${isOpen ? t.collapse : t.expand}: ${node.label}`}
              aria-expanded={isOpen}
              onClick={() => toggle(node.path)}
              sx={{ width: 28, height: 28, flexShrink: 0 }}
            >
              <ChevronRightIcon fontSize="small" sx={{ transition: 'transform .15s', transform: isOpen ? 'rotate(90deg)' : undefined }} />
            </IconButton>
          ) : <Box sx={{ width: 28, flexShrink: 0 }} />}
          <Box sx={{ flex: 1, minWidth: 0 }}>
            <WayMenuItem path={namespacePath(node.path)} label={node.label} selected={selectedNamespace === node.path} end={<Counts count={counts.get(node.path)} />} />
          </Box>
        </Box>
        {kids && isOpen && <Box component="ul" sx={{ m: 0, p: 0 }}>{renderNodes(node.children, depth + 1)}</Box>}
      </Box>
    );
  });

  let all: NamespaceCount | undefined;
  for (const [path, c] of counts) {
    if (path !== '' && path.includes('.')) continue;
    all = { keys: (all?.keys ?? 0) + c.keys, missing: (all?.missing ?? 0) + c.missing };
  }

  return (
    <WayMenu>
      <WayMenuItem path={namespacePath(null)} label={t.allNamespaces} selected={selectedNamespace === null} end={<Counts count={all} />} />
      {hasRootKeys && <WayMenuItem path={namespacePath('')} label={t.rootNamespace} selected={selectedNamespace === ''} end={<Counts count={counts.get('')} />} />}
      {namespaceTree.length > 0 && (
        <Box component="nav" aria-labelledby="cultureway-namespaces" sx={{ mt: 1.5 }}>
          <Box sx={{ display: 'flex', alignItems: 'center', pl: 'var(--way-menu-indent, 12px)', minHeight: 32 }}>
            <Typography id="cultureway-namespaces" color="textSecondary" sx={{ flex: 1, fontSize: '0.75rem', fontWeight: 600, letterSpacing: '0.04em', textTransform: 'uppercase' }}>
              {t.namespaces}
            </Typography>
            {open.size > 0 && (
              <Tooltip title={t.collapseAll}>
                <IconButton size="small" aria-label={t.collapseAll} onClick={() => setOpen(new Set())}><UnfoldLessIcon fontSize="small" /></IconButton>
              </Tooltip>
            )}
          </Box>
          {/* The text of the tree lines up with the items above it: the arrow sits in the indent. */}
          <Box component="ul" sx={{ m: 0, p: 0, pl: 'max(0px, calc(var(--way-menu-indent, 12px) - 32px))' }}>{renderNodes(namespaceTree, 0)}</Box>
        </Box>
      )}
    </WayMenu>
  );
}
