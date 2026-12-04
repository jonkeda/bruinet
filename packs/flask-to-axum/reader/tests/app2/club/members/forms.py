from flask_babel import lazy_gettext as _l
from flask_wtf import FlaskForm
from wtforms import PasswordField, StringField, SubmitField, TextAreaField
from wtforms.validators import DataRequired, EqualTo, Length, ValidationError

from club import db
from club.models import Member


class JoinForm(FlaskForm):
    name = StringField(_l("Name"), validators=[DataRequired(), Length(min=2, max=40)])
    about = TextAreaField("About you", validators=[Length(max=140)])
    password = PasswordField(_l("Password"), validators=[DataRequired()])
    password2 = PasswordField(_l("Repeat password"), validators=[DataRequired(), EqualTo("password")])
    submit = SubmitField(_l("Join"))

    def validate_name(self, name):
        if db.session.scalar(db.select(Member).where(Member.name == name.data)) is not None:
            raise ValidationError(_l("That name is taken."))


class EmptyForm(FlaskForm):
    submit = SubmitField("Submit")


class LeaveForm(EmptyForm):
    pass
