export interface Translations {
  more: string;
  expand: string;
  collapse: string;
  tryAgain: string;
  loadError: string;
  requestFailed: string;
  select: string;
  selectAll: string;
  toDelete: string;
  toReset: string;
  changed: string;
  nothingFound: string;
  nothingFoundText: string;
  noTranslationsText: string;
  typeToConfirm: string;
  defaultCannotBeDeleted: string;
  upTo: string;
  save: string;
  saving: string;
  saved: string;
  saveConflict: string;
  conflictTheirs: string;
  useTheirs: string;
  clearedRestoresDefault: string;
  defaultCannotBeCleared: string;
  restoreDefault: string;
  inheritedFrom: (source: string) => string;
  neutralFile: string;
  useInherited: string;
  addKey: string;
  newKeyLabel: string;
  newKeyPlaceholder: string;
  namespaceLabel: string;
  namespacePlaceholder: string;
  namespaceWillBeCreated: string;
  duplicateKey: string;
  key: string;
  noTranslations: string;
  errors: string;
  unsavedChanges: string;
  searchPlaceholder: string;
  clearFilter: string;
  allNamespaces: string;
  namespaces: string;
  collapseAll: string;
  keyCount: (n: number) => string;
  missingCount: (n: number) => string;
  missingShort: (n: number) => string;
  complete: string;
  missingValue: string;
  onlyMissing: string;
  noMissing: string;
  noMissingText: string;
  showAllKeys: string;
  copyKey: string;
  keyCopied: string;
  rootNamespace: string;
  cancel: string;
  discard: string;
  selected: string;
  deleteSelected: string;
  resetSelected: string;
  restoreSelected: string;
  clearSelection: string;
  confirmDeleteSelected: string;
  confirmResetSelected: string;
  addLanguage: string;
  cultureCodeLabel: string;
  cultureCodePlaceholder: string;
  duplicateLanguage: string;
  deleteLanguage: string;
  hideLanguage: string;
  showLanguage: string;
  confirmDeleteLanguage: string;
  manageLanguages: string;
  setAsDefault: string;
  defaultLanguage: string;
  close: string;
  importExport: string;
  exportTab: string;
  importTab: string;
  formatLabel: string;
  formatJson: string;
  formatXlsx: string;
  languageLabel: string;
  keysLabel: string;
  everyNamespace: string;
  selectedNamespaceOnly: string;
  missingInLabel: string;
  missingInAny: string;
  download: string;
  chooseFile: string;
  fileLanguage: string;
  modeOverwrite: string;
  modeOnlyMissing: string;
  preview: string;
  importNothing: string;
  summaryNew: string;
  summaryChanged: string;
  summaryUnchanged: string;
  summaryKept: string;
  summarySkipped: string;
  unknownLanguages: string;
  addTheseLanguages: string;
  importApply: string;
  importDone: string;
  importSaveFirst: string;
  languagesSaveFirst: string;
  emptyKeyPart: string;
  fileTooLarge: string;
  andMore: string;
  skippedTitle: string;
  changesTitle: string;
  emptyValue: string;
}

export const en: Translations = {
  more: 'More',
  expand: 'Expand',
  collapse: 'Collapse',
  tryAgain: 'Try again',
  loadError: 'Could not load the translations.',
  requestFailed: 'It did not work. Please try again.',
  select: 'Select',
  selectAll: 'Select all',
  toDelete: 'To be deleted',
  toReset: 'Back to default',
  changed: 'Changed',
  nothingFound: 'Nothing found',
  nothingFoundText: 'Try another word or clear the search.',
  noTranslationsText: 'Add the first key, or import a file.',
  typeToConfirm: 'To confirm, type',
  defaultCannotBeDeleted: 'The default language cannot be deleted',
  upTo: 'up to',
  save: 'Save',
  saving: 'Saving...',
  saved: 'Saved',
  saveConflict: 'Someone else changed some of these translations in the meantime, so nothing was saved. Their changes are loaded and yours are kept. Check the marked fields and save again.',
  conflictTheirs: 'Saved by someone else',
  useTheirs: 'Use this value',
  clearedRestoresDefault: 'Saving brings back the default value.',
  defaultCannotBeCleared: 'The default value cannot be removed. Type another one to replace it.',
  restoreDefault: 'Restore',
  inheritedFrom: (source: string) => `Not translated. Shows the text from ${source}.`,
  neutralFile: 'the .resx file without a language',
  useInherited: 'Use this text',
  addKey: 'Add key',
  newKeyLabel: 'Key name',
  newKeyPlaceholder: 'e.g. Validation.Required',
  namespaceLabel: 'Namespace',
  namespacePlaceholder: 'e.g. Validation',
  namespaceWillBeCreated: 'This namespace will be created',
  duplicateKey: 'This key already exists',
  key: 'Key',
  noTranslations: 'No translations',
  errors: 'Errors',
  unsavedChanges: 'Unsaved changes',
  searchPlaceholder: 'Search keys and values',
  clearFilter: 'Clear the search',
  allNamespaces: 'All translations',
  namespaces: 'Namespaces',
  collapseAll: 'Collapse all',
  keyCount: (n: number) => n === 1 ? '1 key' : `${n} keys`,
  missingCount: (n: number) => `missing translations: ${n}`,
  missingShort: (n: number) => `missing ${n}`,
  complete: 'complete',
  missingValue: 'missing',
  onlyMissing: 'Only missing',
  noMissing: 'Nothing is missing',
  noMissingText: 'Every key here has a value in each shown language.',
  showAllKeys: 'Show all keys',
  copyKey: 'Copy the full key',
  keyCopied: 'Key copied',
  rootNamespace: 'Without a namespace',
  cancel: 'Cancel',
  discard: 'Discard',
  selected: 'Selected',
  deleteSelected: 'Delete keys',
  resetSelected: 'Back to default',
  restoreSelected: 'Undo',
  clearSelection: 'Clear selection',
  confirmDeleteSelected: 'The selected keys will be deleted in every language when you save.',
  confirmResetSelected: 'The selected keys will get their default values back when you save.',
  addLanguage: 'Add language',
  cultureCodeLabel: 'Language code',
  cultureCodePlaceholder: 'e.g. fr, es-ES',
  duplicateLanguage: 'This language is already here',
  deleteLanguage: 'Delete language',
  hideLanguage: 'Hide in editor',
  showLanguage: 'Show in editor',
  confirmDeleteLanguage: 'The language and all its translations will be deleted at once. This cannot be undone.',
  manageLanguages: 'Languages',
  setAsDefault: 'Set as default',
  defaultLanguage: 'Default',
  close: 'Close',
  importExport: 'Import / export',
  exportTab: 'Export',
  importTab: 'Import',
  formatLabel: 'Format',
  formatJson: 'JSON, one language',
  formatXlsx: 'Excel, a column per language',
  languageLabel: 'Language',
  keysLabel: 'Keys',
  everyNamespace: 'All namespaces',
  selectedNamespaceOnly: 'Only the selected namespace',
  missingInLabel: 'Only keys without a translation in',
  missingInAny: '(any key)',
  download: 'Download',
  chooseFile: 'Choose a .json or .xlsx file',
  fileLanguage: 'Language of the file',
  modeOverwrite: 'Add new values and update existing ones',
  modeOnlyMissing: 'Only add missing values',
  preview: 'Preview',
  importNothing: 'Nothing to import. Every value in the file is already here.',
  summaryNew: 'new',
  summaryChanged: 'changed',
  summaryUnchanged: 'unchanged',
  summaryKept: 'kept',
  summarySkipped: 'skipped',
  unknownLanguages: 'Languages the editor does not have (skipped):',
  addTheseLanguages: 'Add these languages',
  importApply: 'Import',
  importDone: 'Imported',
  importSaveFirst: 'Save or discard your changes before importing.',
  languagesSaveFirst: 'Save or discard your changes before adding, deleting or choosing the default language.',
  emptyKeyPart: 'Each part of the key between dots needs a name',
  fileTooLarge: 'The file is larger than',
  andMore: 'more',
  skippedTitle: 'Skipped',
  changesTitle: 'Changes',
  emptyValue: '(none)',
};

export const pl: Translations = {
  more: 'Więcej',
  expand: 'Rozwiń',
  collapse: 'Zwiń',
  tryAgain: 'Spróbuj ponownie',
  loadError: 'Nie udało się wczytać tłumaczeń.',
  requestFailed: 'Nie udało się. Spróbuj ponownie.',
  select: 'Zaznacz',
  selectAll: 'Zaznacz wszystkie',
  toDelete: 'Do usunięcia',
  toReset: 'Powrót do domyślnej',
  changed: 'Zmienione',
  nothingFound: 'Nic nie znaleziono',
  nothingFoundText: 'Wpisz inne słowo albo wyczyść wyszukiwanie.',
  noTranslationsText: 'Dodaj pierwszy klucz albo zaimportuj plik.',
  typeToConfirm: 'Aby potwierdzić, wpisz',
  defaultCannotBeDeleted: 'Języka domyślnego nie można usunąć',
  upTo: 'do',
  save: 'Zapisz',
  saving: 'Zapisywanie...',
  saved: 'Zapisano',
  saveConflict: 'Ktoś inny zmienił w międzyczasie część tych tłumaczeń, więc nic nie zapisano. Wczytano jego zmiany, a Twoje zostały zachowane. Sprawdź oznaczone pola i zapisz ponownie.',
  conflictTheirs: 'Zapisane przez kogoś innego',
  useTheirs: 'Użyj tej wartości',
  clearedRestoresDefault: 'Po zapisaniu wróci wartość domyślna.',
  defaultCannotBeCleared: 'Wartości domyślnej nie można usunąć. Wpisz inną, aby ją zastąpić.',
  restoreDefault: 'Przywróć',
  inheritedFrom: (source: string) => `Brak tłumaczenia. Widać tekst z: ${source}.`,
  neutralFile: 'plik .resx bez języka',
  useInherited: 'Użyj tego tekstu',
  addKey: 'Dodaj klucz',
  newKeyLabel: 'Nazwa klucza',
  newKeyPlaceholder: 'np. Walidacja.Wymagane',
  namespaceLabel: 'Przestrzeń nazw',
  namespacePlaceholder: 'np. Walidacja',
  namespaceWillBeCreated: 'Ta przestrzeń nazw zostanie utworzona',
  duplicateKey: 'Ten klucz już istnieje',
  key: 'Klucz',
  noTranslations: 'Brak tłumaczeń',
  errors: 'Błędy',
  unsavedChanges: 'Niezapisane zmiany',
  searchPlaceholder: 'Szukaj kluczy i wartości',
  clearFilter: 'Wyczyść wyszukiwanie',
  allNamespaces: 'Wszystkie tłumaczenia',
  namespaces: 'Przestrzenie nazw',
  collapseAll: 'Zwiń wszystko',
  keyCount: (n: number) => `kluczy: ${n}`,
  missingCount: (n: number) => `brakujące tłumaczenia: ${n}`,
  missingShort: (n: number) => `brak ${n}`,
  complete: 'komplet',
  missingValue: 'brak',
  onlyMissing: 'Tylko brakujące',
  noMissing: 'Niczego nie brakuje',
  noMissingText: 'Każdy klucz tutaj ma wartość w każdym pokazanym języku.',
  showAllKeys: 'Pokaż wszystkie klucze',
  copyKey: 'Kopiuj pełny klucz',
  keyCopied: 'Skopiowano klucz',
  rootNamespace: 'Bez przestrzeni nazw',
  cancel: 'Anuluj',
  discard: 'Odrzuć',
  selected: 'Zaznaczone',
  deleteSelected: 'Usuń klucze',
  resetSelected: 'Przywróć domyślne',
  restoreSelected: 'Cofnij',
  clearSelection: 'Wyczyść zaznaczenie',
  confirmDeleteSelected: 'Po zapisaniu zaznaczone klucze znikną we wszystkich językach.',
  confirmResetSelected: 'Po zapisaniu zaznaczone klucze wrócą do wartości domyślnych.',
  addLanguage: 'Dodaj język',
  cultureCodeLabel: 'Kod języka',
  cultureCodePlaceholder: 'np. fr, es-ES',
  duplicateLanguage: 'Ten język już jest na liście',
  deleteLanguage: 'Usuń język',
  hideLanguage: 'Ukryj w edytorze',
  showLanguage: 'Pokaż w edytorze',
  confirmDeleteLanguage: 'Język i wszystkie jego tłumaczenia znikną od razu. Tego nie można cofnąć.',
  manageLanguages: 'Języki',
  setAsDefault: 'Ustaw jako domyślny',
  defaultLanguage: 'Domyślny',
  close: 'Zamknij',
  importExport: 'Import / eksport',
  exportTab: 'Eksport',
  importTab: 'Import',
  formatLabel: 'Format',
  formatJson: 'JSON, jeden język',
  formatXlsx: 'Excel, kolumna na język',
  languageLabel: 'Język',
  keysLabel: 'Klucze',
  everyNamespace: 'Wszystkie przestrzenie nazw',
  selectedNamespaceOnly: 'Tylko wybrana przestrzeń nazw',
  missingInLabel: 'Tylko klucze bez tłumaczenia na',
  missingInAny: '(dowolny klucz)',
  download: 'Pobierz',
  chooseFile: 'Wybierz plik .json lub .xlsx',
  fileLanguage: 'Język pliku',
  modeOverwrite: 'Dodaj nowe wartości i zaktualizuj istniejące',
  modeOnlyMissing: 'Dodaj tylko brakujące wartości',
  preview: 'Podgląd',
  importNothing: 'Nie ma czego importować. Wszystkie wartości z pliku już tu są.',
  summaryNew: 'nowe',
  summaryChanged: 'zmienione',
  summaryUnchanged: 'bez zmian',
  summaryKept: 'pozostawione',
  summarySkipped: 'pominięte',
  unknownLanguages: 'Języki, których nie ma w edytorze (pominięte):',
  addTheseLanguages: 'Dodaj te języki',
  importApply: 'Importuj',
  importDone: 'Zaimportowano',
  importSaveFirst: 'Zapisz lub odrzuć zmiany przed importem.',
  languagesSaveFirst: 'Zapisz lub odrzuć zmiany przed dodaniem, usunięciem lub wyborem domyślnego języka.',
  emptyKeyPart: 'Każda część klucza między kropkami musi mieć nazwę',
  fileTooLarge: 'Plik jest większy niż',
  andMore: 'więcej',
  skippedTitle: 'Pominięte',
  changesTitle: 'Zmiany',
  emptyValue: '(brak)',
};

export const languages: Record<string, Translations> = { en, pl };
