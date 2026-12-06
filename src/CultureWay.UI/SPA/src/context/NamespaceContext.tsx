import React, { createContext, useContext, useMemo } from 'react';
import { useParams } from 'react-router-dom';
import { useTranslations } from './TranslationsContext.tsx';

export function extractNamespace(key: string): string {
  const i = key.lastIndexOf('.');
  return i > 0 ? key.substring(0, i) : '';
}

export interface NamespaceNode {
  /** Full dotted path from the tree root, e.g. "Admin.Users". */
  path: string;
  /** The node's own segment, e.g. "Users". */
  label: string;
  children: NamespaceNode[];
}

function buildNamespaceTree(namespaces: Iterable<string>): NamespaceNode[] {
  const roots: NamespaceNode[] = [];
  const nodeByPath = new Map<string, NamespaceNode>();

  const ensureNode = (path: string): NamespaceNode => {
    const existing = nodeByPath.get(path);
    if (existing) return existing;

    const lastDot = path.lastIndexOf('.');
    const node: NamespaceNode = {
      path,
      label: lastDot >= 0 ? path.substring(lastDot + 1) : path,
      children: [],
    };
    nodeByPath.set(path, node);

    if (lastDot >= 0) ensureNode(path.substring(0, lastDot)).children.push(node);
    else roots.push(node);

    return node;
  };

  for (const ns of namespaces) ensureNode(ns);

  const sortRecursively = (nodes: NamespaceNode[]) => {
    nodes.sort((a, b) => a.label.localeCompare(b.label));
    for (const node of nodes) sortRecursively(node.children);
  };
  sortRecursively(roots);

  return roots;
}

function flattenPaths(nodes: NamespaceNode[]): string[] {
  const paths: string[] = [];
  const walk = (list: NamespaceNode[]) => {
    for (const node of list) {
      paths.push(node.path);
      walk(node.children);
    }
  };
  walk(nodes);
  return paths;
}

/** Keys under a node, its sub-namespaces included, and how many of them lack a value in a shown language. */
export interface NamespaceCount { keys: number; missing: number }

interface NamespaceContextValue {
  namespaceTree: NamespaceNode[];
  /** By namespace path; '' for the keys without one. Counts the saved translations. */
  counts: Map<string, NamespaceCount>;
  /** Every path present in the tree (including synthesized intermediate nodes), flattened and sorted. */
  namespacePaths: string[];
  hasRootKeys: boolean;
  selectedNamespace: string | null;
}

const NamespaceContext = createContext<NamespaceContextValue>({
  namespaceTree: [],
  counts: new Map(),
  namespacePaths: [],
  hasRootKeys: false,
  selectedNamespace: null,
});

const ROOT_PATH = 'root';
const NAMESPACE_PATH = 'ns/';

/** The namespace in the address, relative to the Way's root: '' all, 'root' the keys without one, 'ns/A.B' a namespace. */
function namespaceOf(path: string): string | null {
  if (path === ROOT_PATH) return '';
  if (path.startsWith(NAMESPACE_PATH)) return decodeURIComponent(path.slice(NAMESPACE_PATH.length)) || null;
  return null;
}

/** The address of a namespace, the other way round. */
export const namespacePath = (ns: string | null) => ns === null ? '' : ns === '' ? ROOT_PATH : `${NAMESPACE_PATH}${encodeURIComponent(ns)}`;

export const NamespaceProvider = ({ children }: { children: React.ReactNode }) => {
  const { translations, cultures, hiddenCultures } = useTranslations();
  // The selection lives in the address, so it can be linked to, goes back with the browser, and closes the shell's
  // menu on narrow screens.
  const selectedNamespace = namespaceOf(useParams()['*'] ?? '');

  const { namespaceTree, namespacePaths, hasRootKeys } = useMemo(() => {
    const nsSet = new Set<string>();
    let rootKeys = false;
    for (const t of translations) {
      const ns = extractNamespace(t.key);
      if (ns) nsSet.add(ns);
      else rootKeys = true;
    }
    const tree = buildNamespaceTree(nsSet);
    return { namespaceTree: tree, namespacePaths: flattenPaths(tree), hasRootKeys: rootKeys };
  }, [translations]);

  const counts = useMemo(() => {
    const shown = cultures.filter(c => !hiddenCultures.has(c.code)).map(c => c.code);
    const filled = new Map<string, Set<string>>();
    for (const t of translations) {
      if (!filled.has(t.key)) filled.set(t.key, new Set());
      // A value inherited from a parent language or the neutral .resx file is still a missing translation.
      if (!t.isInherited && t.value.trim() !== '') filled.get(t.key)!.add(t.culture);
    }
    const result = new Map<string, NamespaceCount>();
    const add = (path: string, missing: boolean) => {
      const c = result.get(path) ?? { keys: 0, missing: 0 };
      c.keys++;
      if (missing) c.missing++;
      result.set(path, c);
    };
    for (const [key, values] of filled) {
      const missing = shown.some(code => !values.has(code));
      const ns = extractNamespace(key);
      if (!ns) { add('', missing); continue; }
      // A key counts for its namespace and every namespace above it.
      let path = ns;
      for (;;) {
        add(path, missing);
        const i = path.lastIndexOf('.');
        if (i < 0) break;
        path = path.substring(0, i);
      }
    }
    return result;
  }, [translations, cultures, hiddenCultures]);

  return (
    <NamespaceContext.Provider
      value={{ namespaceTree, counts, namespacePaths, hasRootKeys, selectedNamespace }}
    >
      {children}
    </NamespaceContext.Provider>
  );
};

export const useNamespace = () => useContext(NamespaceContext);
