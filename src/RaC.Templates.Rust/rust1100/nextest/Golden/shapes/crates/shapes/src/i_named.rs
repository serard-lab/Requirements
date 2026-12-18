pub trait INamed<T: Clone> {
    fn name(&self) -> &str;
    fn nick(&self) -> Option<&str>;
    fn set_nick(&mut self, nick: Option<&str>);
    fn rename(&mut self, name: &str);
    fn visit(&mut self, each: &mut dyn FnMut(T) -> bool) -> Vec<T>;
}
