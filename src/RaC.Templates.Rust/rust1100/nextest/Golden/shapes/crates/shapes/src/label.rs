use crate::Color;
use crate::ITagged;

#[derive(Debug, Clone, PartialEq)]
pub struct Label {
    pub title: String,
    pub tags: Option<Vec<String>>,
    pub color: Color,
}

impl ITagged for Label {
    fn title(&self) -> &str {
        &self.title
    }

    fn tags(&self) -> Option<&[String]> {
        self.tags.as_deref()
    }

    fn color(&self) -> Color {
        self.color
    }
}
