use crate::Color;

pub trait ITagged {
    fn title(&self) -> &str;
    fn tags(&self) -> Option<&[String]>;
    fn color(&self) -> Color;
}
