$(function(){
    $("#ubi-filter-form").hide();

    var source = null;


    /*
    $("#UbiGrouperForm_property, #UbiGrouperForm_place, #UbiGrouperForm_category, #UbiGrouperForm_condition").select2({
        width: '100%'
    });
    */

    //---Загрузка фильтра---
    $.ajax(webroot + '/ubi/threat/filter', {
        dataType: 'json',
        data: {YII_CSRF_TOKEN: $("input[name=YII_CSRF_TOKEN]").val()},
        type: 'POST'
    }).done(function(data){
            $("#ubi-filter-form").fadeIn('fast');
            //---Источник угрозы---
            $('#UbiFilterForm_source').select2({
                placeholder: 'Доступен множественный выбор',
                width: '100%',
                height: '500px'
            });

            if (data.source){
                $("#UbiFilterForm_source").select2("val", data.source);
                source = data.source;
            }
            //---/Источник угрозы---

            //---Объект воздействия---
            $('#UbiFilterForm_object').select2({
                placeholder: 'Доступен множественный выбор',
                width: '100%',
                height: '500px'
            });

            if (data.object){
                $("#UbiFilterForm_object").select2("val", data.object);
                object = data.object;
            }
            //---/Объект воздействия---


            //---Нарушение конфиденциальности---
            if (data.thr_c)
                $("#UbiFilterForm_thr_c").attr('checked', 'checked');
            //---/Нарушение конфиденциальности---

            //---Нарушение целостности---
            if (data.thr_i)
                $("#UbiFilterForm_thr_i").attr('checked', 'checked');
            //---/Нарушение целостности---

            //---Нарушение доступности---
            if (data.thr_a)
                $("#UbiFilterForm_thr_a").attr('checked', 'checked');
            //---/Нарушение доступности---

            /*---Класс уязвимости---
            $('#UbiFilterForm_clvul').select2({
                width: '100%',
                height: '500px'
            });*/


            if (data.clvul)
                $("#UbiFilterForm_clvul").select2("val", data.clvul);
            //---/Класс уязвимости---

            /*---Тип ПО---
            $.ajax('/ubi/softtypes', {
                dataType: 'json',
                data: {YII_CSRF_TOKEN: $("input[name=YII_CSRF_TOKEN]").val()},
                type: 'POST'
            }).done(function(data){
                $('#UbiFilterForm_potypes').select2({
                    width: '100%',
                    multiple: true,
                    height: '500px',
                    escapeMarkup: function(m) {return m;},
                    data: data, //[{'id':1, 'text': '&nbsp;'}],
                    placeholder: 'Выберите типы ПО'
                });
            });

            if (data.potypes){
                $("#UbiFilterForm_potypes").val(data.potypes);
            }
            //---/Тип ПО---*/
    });
    //---/Загрузка фильтра---

    /*--- Контекстный поиск угроз ---*/
    var ajaxUpdateTimeout;
    var ajaxRequest;
    $('input#search').keyup(function(){
        ajaxRequest = $(this).serialize();
        clearTimeout(ajaxUpdateTimeout);
        ajaxUpdateTimeout = setTimeout(function () {
                $.fn.yiiListView.update(
                    'threats',
                    {data: ajaxRequest}
                )
            },
            500
        );
    });
    /*--- /Контекстный поиск угроз ---*/

    //Подсказка поиска
    $('.context-search').tooltip({
        trigger: 'hover'
    });

    //Подсказки фильтра
    $('.help-hint').popover({
        trigger: 'click',
        html: true,
        placement: 'auto'
    });

    //Скрывалка подсказок
    $("body").on('click', function(e){
        $("[data-toggle=popover]").each(function(){
            if (!$(this).is(e.target) && $(this).has(e.target).length === 0 && $(".popover").has(e.target).length ===0)
                $(this).popover('hide');
        });
    });

});


