use std::collections::HashMap;
use std::hash::Hash;

/// A dictionary built entry by entry. The last value of a key wins.
#[derive(Debug, Clone)]
pub struct DictionaryBuilder<TKey, TValue> {
    entries: HashMap<TKey, TValue>,
}

impl<TKey: Clone + Eq + Hash, TValue: Clone> DictionaryBuilder<TKey, TValue> {
    pub fn new() -> Self {
        Self {
            entries: HashMap::new(),
        }
    }

    /// BUILDER:OP-DICTIONARY-WITH
    pub fn with(&mut self, key: TKey, value: TValue) -> &mut Self {
        self.entries.insert(key, value);
        self
    }

    /// BUILDER:OP-DICTIONARY-BUILD
    pub fn build(&self) -> HashMap<TKey, TValue> {
        self.entries.clone()
    }
}

impl<TKey: Clone + Eq + Hash, TValue: Clone> Default for DictionaryBuilder<TKey, TValue> {
    fn default() -> Self {
        Self::new()
    }
}
