using System;
using System.Data;
using Dapper;

namespace SmartSocietynet48.Infrastructure.Persistence
{
    public sealed class CivilDateTypeHandler : SqlMapper.TypeHandler<CivilDate>
    {
        public override void SetValue(IDbDataParameter parameter, CivilDate value)
        {
            parameter.Value = value.ToDateTime();
            parameter.DbType = DbType.Date;
        }

        public override CivilDate Parse(object value)
        {
            if (value is DateTime date)
                return CivilDate.FromDateTime(date);
            if (value is string text && CivilDate.TryParseExact(
                    text, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None, out var result))
                return result;
            throw new InvalidOperationException("The database returned an invalid civil date.");
        }
    }
}
