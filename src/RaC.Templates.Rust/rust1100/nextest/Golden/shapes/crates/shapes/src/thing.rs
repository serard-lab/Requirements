use crate::Color;
use crate::IEvent;
use crate::IMessage;
use crate::INamed;
use crate::ITagged;
use crate::Options;

#[derive(Debug)]
pub struct Thing<T> {
    // The state goes here, in place of this field.
    _state: std::marker::PhantomData<T>,
}

impl<T: Clone> Thing<T> {
    pub fn new(item: T) -> Self {
        let _ = item;
        todo!()
    }

    pub fn with_item_and_size_and_ratio(item: T, size: i64, ratio: Option<f64>) -> Self {
        let _ = item;
        let _ = size;
        let _ = ratio;
        todo!()
    }

    pub fn item(&self) -> &T {
        todo!()
    }

    pub fn last(&self) -> Option<&T> {
        todo!()
    }

    pub fn size(&self) -> i64 {
        todo!()
    }

    pub fn set_size(&mut self, size: i64) {
        let _ = size;
        todo!()
    }

    pub fn name(&self) -> &str {
        todo!()
    }

    pub fn nick(&self) -> Option<&str> {
        todo!()
    }

    pub fn set_nick(&mut self, nick: Option<&str>) {
        let _ = nick;
        todo!()
    }

    pub fn rename(&mut self, name: &str) {
        let _ = name;
        todo!()
    }

    pub fn visit(&mut self, each: impl FnMut(T) -> bool) -> Vec<T> {
        let _ = each;
        todo!()
    }

    pub fn find(&mut self, name: &str) -> Option<T> {
        let _ = name;
        todo!()
    }

    pub fn find_with_key_and_done(
        &mut self,
        key: impl FnMut(T) -> Option<String>,
        done: impl FnMut(),
    ) -> Option<Vec<Option<String>>> {
        let _ = key;
        let _ = done;
        todo!()
    }

    /// SHAPES:OP-SEND
    pub fn send(&mut self, message: &IMessage) -> Option<IEvent> {
        let _ = message;
        todo!("SHAPES:OP-SEND")
    }

    pub fn link(&mut self, other: &dyn ITagged, r#type: Color) -> Box<dyn ITagged> {
        let _ = other;
        let _ = r#type;
        todo!()
    }

    pub fn make<U: Clone>(first: U, all: &[Option<U>]) -> Options {
        let _ = first;
        let _ = all;
        todo!()
    }
}

impl<T: Clone> INamed<T> for Thing<T> {
    fn name(&self) -> &str {
        Self::name(self)
    }

    fn nick(&self) -> Option<&str> {
        Self::nick(self)
    }

    fn set_nick(&mut self, nick: Option<&str>) {
        Self::set_nick(self, nick);
    }

    fn rename(&mut self, name: &str) {
        Self::rename(self, name);
    }

    fn visit(&mut self, each: &mut dyn FnMut(T) -> bool) -> Vec<T> {
        Self::visit(self, each)
    }
}
