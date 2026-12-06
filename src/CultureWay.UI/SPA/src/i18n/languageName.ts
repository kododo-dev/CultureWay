import { useMemo } from 'react';
import { useI18n } from './I18nContext.tsx';

/** The name of a culture in the editor's language, e.g. German for de; the code when there is none. */
export function useLanguageName() {
  const { lang } = useI18n();
  return useMemo(() => {
    const names = new Intl.DisplayNames([lang, 'en'], { type: 'language', fallback: 'code' });
    return (code: string) => {
      try {
        const name = names.of(code) ?? code;
        return name.charAt(0).toLocaleUpperCase(lang) + name.slice(1);
      } catch {
        return code;
      }
    };
  }, [lang]);
}
